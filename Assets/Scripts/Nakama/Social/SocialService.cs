using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cuvara.Netcode.Social;
using Nakama;
using Scripts.Nakama;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Scripts.Nakama.Social
{
    /// <summary>Owns the social client for the current Nakama session.</summary>
    /// <remarks>
    /// This root entry point waits for login after container construction, then keeps watching
    /// the login generation so sign-out and a subsequent login receive a fresh social client.
    /// </remarks>
    public sealed class SocialService : IStartable, ISocialMatchSource, IDisposable
    {
        readonly NakamaSessionService _session;
        readonly IChatFilter _filter;
        readonly ISocialClientFactory _factory;
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        UniTaskCompletionSource<ISocialClient> _connectCompletion;
        UniTaskCompletionSource<bool> _restoreCompletion;
        ISocialClient _client;
        bool _connecting;
        int _loginGeneration = -1;

        /// <summary>
        /// Game id the backend assumes when a session carries no non-empty <c>game</c> variable
        /// (ADR-33, <c>DefaultGameID</c>). The client sends no game variable at authenticate today.
        /// </summary>
        public const string DefaultGameId = "cuvara";

        /// <summary>Returns the session's non-empty <c>game</c> variable, or <see cref="DefaultGameId"/> (ADR-33).</summary>
        public static string ResolveGameId(ISession session)
        {
            return session?.Vars != null &&
                   session.Vars.TryGetValue("game", out var game) &&
                   !string.IsNullOrWhiteSpace(game)
                ? game
                : DefaultGameId;
        }

        /// <inheritdoc />
        public event Action Connected;

        /// <inheritdoc />
        public event Action Closed;

        /// <inheritdoc />
        public bool IsConnected => _client != null;

        /// <inheritdoc />
        public IMatchmakingService Matchmaking => RequireClient().Matchmaking;

        /// <summary>Current chat service.</summary>
        public IChatService Chat => RequireClient().Chat;

        /// <summary>Current friends service.</summary>
        public IFriendsService Friends => RequireClient().Friends;

        /// <summary>Current guild service.</summary>
        public IGuildService Guild => RequireClient().Guild;

        /// <summary>Creates an unconnected service.</summary>
        [Inject]
        public SocialService(NakamaSessionService session, IChatFilter filter)
            : this(session, filter, new NakamaSocialClientFactory())
        {
        }

        /// <summary>Creates a service with an injectable client factory for EditMode tests.</summary>
        public SocialService(NakamaSessionService session, IChatFilter filter, ISocialClientFactory factory)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _filter = filter ?? throw new ArgumentNullException(nameof(filter));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <summary>Starts the post-login poll loop.</summary>
        public void Start()
        {
            WatchSessionAsync(_lifetime.Token).Forget();
        }

        async UniTaskVoid WatchSessionAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (_session.Session == null)
                {
                    if (_client != null)
                    {
                        await CloseAsync();
                    }

                    await UniTask.Delay(100, cancellationToken: cancellationToken);
                    continue;
                }

                if (_client == null || !_session.IsSessionValid || _loginGeneration != _session.LoginGeneration)
                {
                    try
                    {
                        await ConnectAsync(cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                        // Placeholder backoff until a reconnect policy is configured.
                        await UniTask.Delay(TimeSpan.FromSeconds(5), cancellationToken: cancellationToken);
                    }
                }
                else
                {
                    await UniTask.Delay(100, cancellationToken: cancellationToken);
                }
            }
        }

        /// <summary>Connects once authentication is valid; concurrent calls share one operation.</summary>
        public UniTask ConnectAsync(CancellationToken cancellationToken = default)
        {
            if (_connecting)
            {
                return _connectCompletion.Task;
            }

            _connecting = true;
            var completion = new UniTaskCompletionSource<ISocialClient>();
            _connectCompletion = completion;
            ConnectCoreAsync(cancellationToken, completion).Forget();
            return completion.Task;
        }

        async UniTaskVoid ConnectCoreAsync(
            CancellationToken cancellationToken,
            UniTaskCompletionSource<ISocialClient> completion)
        {
            try
            {
                if (_session.Session == null)
                {
                    throw new InvalidOperationException("Authenticate before connecting social services.");
                }

                if (!_session.IsSessionValid && !await RestoreSessionAsync(cancellationToken))
                {
                    if (_client != null)
                    {
                        await CloseAsync();
                    }

                    throw new InvalidOperationException(
                        "Nakama session expired and could not be restored for social services.");
                }

                var loginGeneration = _session.LoginGeneration;

                if (_client != null && _loginGeneration != _session.LoginGeneration)
                {
                    await CloseAsync();
                }

                if (_client != null)
                {
                    completion.TrySetResult(_client);
                    return;
                }

                var session = _session.Session;
                var game = ResolveGameId(session);

                var client = await _factory.CreateAndConnectAsync(
                    _session, RefreshSessionAsync, game, session.UserId, _filter, cancellationToken);
                if (!_session.IsSessionValid || _session.LoginGeneration != loginGeneration)
                {
                    try
                    {
                        await client.CloseAsync();
                    }
                    finally
                    {
                        client.Dispose();
                    }
                    throw new InvalidOperationException("Nakama session changed while connecting social services.");
                }

                _client = client;
                _loginGeneration = _session.LoginGeneration;
                Connected?.Invoke();
                completion.TrySetResult(client);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
            finally
            {
                _connecting = false;
                if (ReferenceEquals(_connectCompletion, completion))
                {
                    _connectCompletion = null;
                }
            }
        }

        async UniTask<ISession> RefreshSessionAsync(CancellationToken cancellationToken)
        {
            if (_session.Session == null)
            {
                return null;
            }

            if (!_session.IsSessionValid && !await RestoreSessionAsync(cancellationToken))
            {
                return null;
            }

            return _session.Session;
        }

        async UniTask<bool> RestoreSessionAsync(CancellationToken cancellationToken)
        {
            if (_restoreCompletion != null)
            {
                return await _restoreCompletion.Task;
            }

            var completion = new UniTaskCompletionSource<bool>();
            _restoreCompletion = completion;
            RestoreSessionCoreAsync(cancellationToken, completion).Forget();
            return await completion.Task;
        }

        async UniTaskVoid RestoreSessionCoreAsync(
            CancellationToken cancellationToken,
            UniTaskCompletionSource<bool> completion)
        {
            try
            {
                var previous = _session.Session;
                var previousVars = previous?.Vars;
                var restored = await _session.RestoreSessionAsync(cancellationToken);
                if (restored && previousVars != null && _session.Session?.Vars != null)
                {
                    foreach (var pair in previousVars)
                    {
                        if (!_session.Session.Vars.ContainsKey(pair.Key))
                        {
                            _session.Session.Vars[pair.Key] = pair.Value;
                        }
                    }
                }

                completion.TrySetResult(restored);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
            finally
            {
                if (ReferenceEquals(_restoreCompletion, completion))
                {
                    _restoreCompletion = null;
                }
            }
        }

        /// <summary>Closes and disposes the social client in documented order.</summary>
        public async UniTask CloseAsync()
        {
            if (_client == null)
            {
                return;
            }

            var client = _client;
            Closed?.Invoke();
            _client = null;
            try
            {
                await client.CloseAsync();
            }
            finally
            {
                client.Dispose();
            }
        }

        ISocialClient RequireClient()
        {
            return _client ?? throw new InvalidOperationException("Social services are not connected.");
        }

        /// <summary>Cancels startup and begins an orderly close for application shutdown.</summary>
        public void Dispose()
        {
            _lifetime.Cancel();
            // Unity disposal has no awaiter; normal callers should use CloseAsync first.
            if (_client != null)
            {
                CloseAsync().Forget();
            }

            _lifetime.Dispose();
        }
    }
}
