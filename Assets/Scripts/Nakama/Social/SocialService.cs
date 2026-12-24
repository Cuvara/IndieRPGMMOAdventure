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
        ISocialClient _client;
        bool _connecting;
        int _loginGeneration = -1;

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
                if (!_session.IsSessionValid)
                {
                    if (_client != null)
                    {
                        await CloseAsync();
                    }

                    await UniTask.Delay(100, cancellationToken: cancellationToken);
                    continue;
                }

                if (_client == null || _loginGeneration != _session.LoginGeneration)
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
            _connectCompletion = new UniTaskCompletionSource<ISocialClient>();
            ConnectCoreAsync(cancellationToken, _connectCompletion).Forget();
            return _connectCompletion.Task;
        }

        async UniTaskVoid ConnectCoreAsync(
            CancellationToken cancellationToken,
            UniTaskCompletionSource<ISocialClient> completion)
        {
            try
            {
                if (!_session.IsSessionValid)
                {
                    throw new InvalidOperationException("Authenticate before connecting social services.");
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
                if (session.Vars == null ||
                    !session.Vars.TryGetValue("game", out var game) ||
                    string.IsNullOrEmpty(game))
                {
                    throw new InvalidOperationException(
                        "Nakama session is missing required 'game' variable (ADR-33).");
                }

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
                _connectCompletion = null;
            }
        }

        async UniTask<ISession> RefreshSessionAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsSessionValid && !await _session.RestoreSessionAsync(cancellationToken))
            {
                return null;
            }

            return _session.Session;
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
