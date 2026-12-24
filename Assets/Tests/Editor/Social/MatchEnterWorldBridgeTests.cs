using System;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Cuvara.Netcode.Social;
using Scripts.Nakama.Social;

namespace Tests.Editor.Social
{
    public sealed class MatchEnterWorldBridgeTests
    {
        [Test]
        public void MatchFoundPassesContentAndParty()
        {
            var source = new FakeSource();
            var connector = new FakeConnector();
            using (var bridge = new MatchEnterWorldBridge(source, connector))
            {
                bridge.Start();
                source.Raise(new MatchFound("abc", "dungeon", DateTime.UtcNow.AddMinutes(1)));
            }

            Assert.AreEqual("dungeon", connector.ContentId);
            Assert.AreEqual("m:abc", connector.PartyId);
        }

        [Test]
        public void SecondMatchWhileFirstIsPendingIsIgnored()
        {
            var source = new FakeSource();
            var connector = new PendingConnector();
            using (var bridge = new MatchEnterWorldBridge(source, connector))
            {
                bridge.Start();
                source.Raise(new MatchFound("one", "dungeon", DateTime.UtcNow));
                source.Raise(new MatchFound("two", "dungeon", DateTime.UtcNow));
            }

            Assert.AreEqual(1, connector.Calls);
            connector.Complete();
        }

        [Test]
        public void ClosedSourceDoesNotForwardMatch()
        {
            var source = new FakeSource();
            var connector = new FakeConnector();
            using (var bridge = new MatchEnterWorldBridge(source, connector))
            {
                bridge.Start();
                source.RaiseClosed();
                source.Raise(new MatchFound("abc", "dungeon", DateTime.UtcNow));
            }

            Assert.IsFalse(source.IsConnected);
            Assert.AreEqual(0, connector.Calls);
        }

        [Test]
        public void ThrowingConnectorIsLoggedAndDoesNotEscapeRaise()
        {
            var source = new FakeSource();
            using (var bridge = new MatchEnterWorldBridge(source, new ThrowingConnector()))
            {
                bridge.Start();
                LogAssert.Expect(LogType.Exception, new Regex("social connector failure"));
                Assert.DoesNotThrow(() => source.Raise(new MatchFound("abc", "dungeon", DateTime.UtcNow)));
            }
        }

        [Test]
        public void DisposeUnsubscribes()
        {
            var source = new FakeSource();
            var connector = new FakeConnector();
            var bridge = new MatchEnterWorldBridge(source, connector);
            bridge.Start();
            bridge.Dispose();
            source.Raise(new MatchFound("abc", "dungeon", DateTime.UtcNow));
            Assert.AreEqual(0, connector.Calls);
        }

        sealed class FakeSource : ISocialMatchSource
        {
            readonly FakeMatchmaking _matchmaking = new FakeMatchmaking();
            public event Action Connected;
            public event Action Closed;
            public bool IsConnected { get; private set; } = true;
            public IMatchmakingService Matchmaking => _matchmaking;
            public void Raise(MatchFound match) => _matchmaking.Raise(match);
            public void RaiseClosed() { IsConnected = false; Closed?.Invoke(); }
        }

        sealed class FakeConnector : ISocialWorldConnector
        {
            public int Calls;
            public string ContentId;
            public string PartyId;
            public UniTask ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct)
            {
                Calls++;
                ContentId = contentId;
                PartyId = partyId;
                return UniTask.CompletedTask;
            }
        }

        sealed class PendingConnector : ISocialWorldConnector
        {
            readonly UniTaskCompletionSource _completion = new UniTaskCompletionSource();
            public int Calls;
            public UniTask ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct)
            {
                Calls++;
                return _completion.Task;
            }
            public void Complete() => _completion.TrySetResult();
        }

        sealed class ThrowingConnector : ISocialWorldConnector
        {
            public UniTask ConnectToDungeonAsync(string contentId, string partyId, CancellationToken ct)
                => UniTask.FromException(new InvalidOperationException("social connector failure"));
        }

        sealed class FakeMatchmaking : IMatchmakingService
        {
            public event Action<MatchFound> MatchFound;
            public event Action<MatchmakerTimeout> TicketTimedOut;
            public event Action<MatchCancelled> MatchCancelled;
            public event Action<MatchmakingState> StateChanged;
            public MatchmakingState State => MatchmakingState.Idle;
            public MatchmakingTicket CurrentTicket => null;
            public UniTask<MatchmakingTicket> QueueAsync(string contentId, CancellationToken cancellationToken = default) => UniTask.FromResult<MatchmakingTicket>(null);
            public UniTask CancelAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;
            public void Raise(MatchFound match) => MatchFound?.Invoke(match);
        }
    }
}
