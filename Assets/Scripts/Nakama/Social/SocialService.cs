using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cuvara.Netcode.Social;
using Cuvara.Netcode.Social.Nakama;
using Nakama;
using Scripts.Nakama;
using UnityEngine;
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
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        UniTask _connectTask;
        NakamaSocialClient _client;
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
        public IGuildService Guild => RequireClient().Guilds;

        /// <summary>Creates an unconnected service.</summary>
        public SocialService(NakamaSessionService session, IChatFilter filter)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _filter = filter ?? throw new ArgumentNullException(nameof(filter));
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
            if (_connectTask.Status == UniTaskStatus.Pending)
            {
                return _connectTask;
            }

            _connectTask = ConnectCoreAsync(cancellationToken);
            return _connectTask;
        }

        async UniTask ConnectCoreAsync(CancellationToken cancellationToken)
        {
            if (!_session.IsSessionValid)
            {
                throw new InvalidOperationException("Authenticate before connecting social services.");
            }

            if (_client != null && _loginGeneration != _session.LoginGeneration)
            {
                await CloseAsync();
            }

            if (_client != null)
            {
                return;
            }

            var session = _session.Session;
            if (session.Variables == null ||
                !session.Variables.TryGetValue("game", out var game) ||
                string.IsNullOrEmpty(game))
            {
                throw new InvalidOperationException(
                    "Nakama session is missing required 'game' variable (ADR-33).");
            }

            _client = NakamaSocial.Create(
                _session.Client,
                _session.Client.NewSocket(),
                RefreshSessionAsync,
                game,
                session.UserId,
                new NakamaSocialOptions
                {
                    ChatGuard = new ChatSendGuard(_filter)
                });

            await _client.Connection.ConnectAsync(cancellationToken);
            _loginGeneration = _session.LoginGeneration;
            Connected?.Invoke();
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
            await client.CloseAsync();
            client.Dispose();
        }

        NakamaSocialClient RequireClient()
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
