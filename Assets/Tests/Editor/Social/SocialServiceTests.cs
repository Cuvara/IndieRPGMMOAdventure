using System;
using System.Reflection;
using System.Threading;
using Cuvara.Netcode.Social;
using Cysharp.Threading.Tasks;
using Nakama;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Social;

namespace Tests.Editor.Social
{
    public sealed class SocialServiceTests
    {
        [Test]
        public void ConstructionDoesNotConnect()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.IsFalse(service.IsConnected);
            }
        }

        [Test]
        public void ChatBeforeConnectThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.Throws<InvalidOperationException>(() => { var unused = service.Chat; });
            }
        }

        [Test]
        public void ConnectWithoutSessionThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter(), new FakeFactory()))
            {
                Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ConnectAsync());
            }
        }

        [Test]
        public void NewLoginGenerationCreatesANewClient()
        {
            using (var session = AuthenticatedSession())
            {
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    service.ConnectAsync().GetAwaiter().GetResult();
                    session.SignOut();
                    ApplySession(session);
                    service.ConnectAsync().GetAwaiter().GetResult();
                    Assert.That(factory.CreateCalls, Is.EqualTo(2));
                    Assert.That(service.IsConnected, Is.True);
                }
            }
        }

        [Test]
        public void FailedConnectLeavesDisconnectedAndRetrySucceeds()
        {
            using (var session = AuthenticatedSession())
            {
                var factory = new FakeFactory { Failure = new InvalidOperationException("connect_failed") };
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ConnectAsync());
                    Assert.That(service.IsConnected, Is.False);
                    factory.Failure = null;
                    service.ConnectAsync().GetAwaiter().GetResult();
                    Assert.That(factory.CreateCalls, Is.EqualTo(2));
                    Assert.That(service.IsConnected, Is.True);
                }
            }
        }

        [Test]
        public void CloseThenConnectCreatesAReplacementClient()
        {
            using (var session = AuthenticatedSession())
            {
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    service.ConnectAsync().GetAwaiter().GetResult();
                    service.CloseAsync().GetAwaiter().GetResult();
                    Assert.That(service.IsConnected, Is.False);
                    service.ConnectAsync().GetAwaiter().GetResult();
                    Assert.That(factory.CreateCalls, Is.EqualTo(2));
                    Assert.That(service.IsConnected, Is.True);
                }
            }
        }

        private static NakamaSessionService AuthenticatedSession()
        {
            var service = new NakamaSessionService(new NakamaSettings());
            ApplySession(service);
            return service;
        }

        private static void ApplySession(NakamaSessionService service)
        {
            var token = FakeJwt("user-1");
            var session = global::Nakama.Session.Restore(token, token);
            session.Vars["game"] = "game-1";
            typeof(NakamaSessionService).GetProperty(nameof(NakamaSessionService.Session), BindingFlags.Instance | BindingFlags.Public)
                .SetValue(service, session, null);
        }

        private static string FakeJwt(string userId)
        {
            var payload = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
                "{\"uid\":\"" + userId + "\",\"usn\":\"tester\",\"exp\":" +
                DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() + "}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "eyJhbGciOiJIUzI1NiJ9." + payload + ".sig";
        }

        private sealed class FakeFactory : ISocialClientFactory
        {
            public int CreateCalls { get; private set; }
            public Exception Failure { get; set; }

            public UniTask<ISocialClient> CreateAndConnectAsync(
                NakamaSessionService session,
                Func<CancellationToken, UniTask<ISession>> sessionProvider,
                string game,
                string userId,
                IChatFilter filter,
                CancellationToken cancellationToken)
            {
                this.CreateCalls++;
                if (this.Failure != null)
                {
                    return UniTask.FromException<ISocialClient>(this.Failure);
                }

                return UniTask.FromResult<ISocialClient>(new FakeClient());
            }
        }

        private sealed class FakeClient : ISocialClient
        {
            public IMatchmakingService Matchmaking => null;
            public IChatService Chat => null;
            public IFriendsService Friends => null;
            public IGuildService Guild => null;
            public UniTask CloseAsync() => UniTask.CompletedTask;
            public void Dispose() { }
        }
    }
}
