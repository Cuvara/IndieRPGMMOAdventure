using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cuvara.Netcode.Social;
using UnityEngine;
using VContainer.Unity;

namespace Scripts.Nakama.Social
{
    /// <summary>Routes one social match into the existing enter-world path.</summary>
    /// <remarks>Handlers exist only while SocialService has a connected matchmaking client.</remarks>
    public sealed class MatchEnterWorldBridge : IStartable, IDisposable
    {
        readonly ISocialMatchSource _social;
        readonly ISocialWorldConnector _connector;
        CancellationTokenSource _connectCancellation;
        bool _attached;

        /// <summary>Creates a lifecycle-managed bridge.</summary>
        public MatchEnterWorldBridge(ISocialMatchSource social, ISocialWorldConnector connector)
        {
            _social = social ?? throw new ArgumentNullException(nameof(social));
            _connector = connector ?? throw new ArgumentNullException(nameof(connector));
        }

        /// <summary>Subscribes to social lifecycle notifications.</summary>
        public void Start()
        {
            _social.Connected += Attach;
            _social.Closed += Detach;
            if (_social.IsConnected)
            {
                Attach();
            }
        }

        void Attach()
        {
            if (_attached)
            {
                return;
            }

            _social.Matchmaking.MatchFound += OnMatchFound;
            _attached = true;
        }

        void Detach()
        {
            if (!_attached)
            {
                return;
            }

            _social.Matchmaking.MatchFound -= OnMatchFound;
            _attached = false;
        }

        void OnMatchFound(MatchFound match)
        {
            if (_connectCancellation != null)
            {
                Debug.Log("[Social] Ignoring MatchFound while enter-world is already running.");
                return;
            }

            _connectCancellation = new CancellationTokenSource();
            ConnectAsync(match, _connectCancellation.Token).Forget();
        }

        async UniTaskVoid ConnectAsync(MatchFound match, CancellationToken cancellationToken)
        {
            try
            {
                await _connector.ConnectToDungeonAsync(
                    match.ContentId,
                    match.PartyIdForEnterWorld,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _connectCancellation?.Dispose();
                _connectCancellation = null;
            }
        }

        /// <summary>Detaches handlers and cancels an in-flight call during disposal.</summary>
        public void Dispose()
        {
            _social.Connected -= Attach;
            _social.Closed -= Detach;
            Detach();
            _connectCancellation?.Cancel();
        }
    }
}
