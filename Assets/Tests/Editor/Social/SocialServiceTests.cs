using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cuvara.Netcode.Social;
using Cysharp.Threading.Tasks;
using Nakama;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Social;
using UnityEngine;

namespace Tests.Editor.Social
{
    public sealed class SocialServiceTests
    {
        const string AuthTokenKey = "nakama.auth_token";
        const string RefreshTokenKey = "nakama.refresh_token";
        string savedAuthToken;
        string savedRefreshToken;

        [SetUp]
        public void SaveSessionPrefs()
        {
            this.savedAuthToken = PlayerPrefs.GetString(AuthTokenKey, null);
            this.savedRefreshToken = PlayerPrefs.GetString(RefreshTokenKey, null);
            PlayerPrefs.DeleteKey(AuthTokenKey);
            PlayerPrefs.DeleteKey(RefreshTokenKey);
        }

        [TearDown]
        public void RestoreSessionPrefs()
        {
            PlayerPrefs.DeleteKey(AuthTokenKey);
            PlayerPrefs.DeleteKey(RefreshTokenKey);
            if (!string.IsNullOrEmpty(this.savedAuthToken)) PlayerPrefs.SetString(AuthTokenKey, this.savedAuthToken);
            if (!string.IsNullOrEmpty(this.savedRefreshToken)) PlayerPrefs.SetString(RefreshTokenKey, this.savedRefreshToken);
            PlayerPrefs.Save();
        }

        [Test]
        public void ConstructionDoesNotConnect()
        {
            using (var session = new NakamaSessionService(new NakamaSettings(), new RefreshingHttp(FakeJwt("user-1"))))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.IsFalse(service.IsConnected);
            }
        }

        [Test]
        public void ChatBeforeConnectThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings(), new RefreshingHttp(FakeJwt("user-1"))))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.Throws<InvalidOperationException>(() => { var unused = service.Chat; });
            }
        }

        [Test]
        public void ConnectWithoutSessionThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings(), new RefreshingHttp(FakeJwt("user-1"))))
            using (var service = new SocialService(session, new SharedChatFilter(), new FakeFactory()))
            {
                Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ConnectAsync());
            }
        }

        [Test]
        public void ConnectWithoutGameVariableUsesDefaultGame()
        {
            using (var session = AuthenticatedSession())
            {
                session.Session.Vars.Remove("game");
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    Assert.DoesNotThrowAsync(async () => await service.ConnectAsync());
                    Assert.IsTrue(service.IsConnected);
                    Assert.AreEqual(SocialService.DefaultGameId, factory.LastGame);
                }
            }
        }

        [Test]
        public void ConnectWithEmptyGameVariableUsesDefaultGame()
        {
            using (var session = AuthenticatedSession())
            {
                session.Session.Vars["game"] = string.Empty;
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    Assert.DoesNotThrowAsync(async () => await service.ConnectAsync());
                    Assert.IsTrue(service.IsConnected);
                    Assert.AreEqual(SocialService.DefaultGameId, factory.LastGame);
                }
            }
        }

        [Test]
        public void ConnectWithGameVariableUsesIt()
        {
            using (var session = AuthenticatedSession())
            {
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    Assert.DoesNotThrowAsync(async () => await service.ConnectAsync());
                    Assert.AreEqual("game-1", factory.LastGame);
                }
            }
        }

        [Test]
        public void ResolveGameIdFallsBackToDefault()
        {
            Assert.AreEqual(SocialService.DefaultGameId, SocialService.ResolveGameId(null));
            using (var session = AuthenticatedSession())
            {
                session.Session.Vars.Remove("game");
                Assert.AreEqual(SocialService.DefaultGameId, SocialService.ResolveGameId(session.Session));
                session.Session.Vars["game"] = "  ";
                Assert.AreEqual(SocialService.DefaultGameId, SocialService.ResolveGameId(session.Session));
                session.Session.Vars["game"] = "game-1";
                Assert.AreEqual("game-1", SocialService.ResolveGameId(session.Session));
            }
        }

        [Test]
        public void SynchronouslyFailingFactoryThrowsOriginalException()
        {
            using (var session = AuthenticatedSession())
            using (var service = new SocialService(
                session,
                new SharedChatFilter(),
                new FakeFactory { Failure = new InvalidOperationException("connect_failed") }))
            {
                var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ConnectAsync());
                Assert.That(exception.Message, Is.EqualTo("connect_failed"));
            }
        }

        [Test]
        public void ExpiredSessionRestoresAndConnectsAgain()
        {
            var expiredToken = FakeJwt("user-1", TimeSpan.FromHours(-1));
            var refreshToken = FakeJwt("user-1", TimeSpan.FromHours(24));
            var restoredToken = FakeJwt("user-1", TimeSpan.FromHours(1));
            PlayerPrefs.SetString(AuthTokenKey, expiredToken);
            PlayerPrefs.SetString(RefreshTokenKey, refreshToken);
            PlayerPrefs.Save();

            var http = new RefreshingHttp(restoredToken);
            using (var session = new NakamaSessionService(new NakamaSettings(), http))
            {
                var expired = global::Nakama.Session.Restore(expiredToken, refreshToken);
                expired.Vars["game"] = "game-1";
                SetSession(session, expired);
                var factory = new FakeFactory();
                using (var service = new SocialService(session, new SharedChatFilter(), factory))
                {
                    service.ConnectAsync().GetAwaiter().GetResult();
                    Assert.That(factory.CreateCalls, Is.EqualTo(1));
                    Assert.That(service.IsConnected, Is.True);
                    Assert.That(session.IsSessionValid, Is.True);
                    Assert.That(http.RefreshCalls, Is.EqualTo(1));
                }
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
            var service = new NakamaSessionService(new NakamaSettings(), new RefreshingHttp(FakeJwt("user-1")));
            ApplySession(service);
            return service;
        }

        private static void ApplySession(NakamaSessionService service)
        {
            var token = FakeJwt("user-1");
            var session = global::Nakama.Session.Restore(token, token);
            session.Vars["game"] = "game-1";
            SetSession(service, session);
        }

        private static void SetSession(NakamaSessionService service, ISession session)
        {
            typeof(NakamaSessionService).GetProperty(nameof(NakamaSessionService.Session), BindingFlags.Instance | BindingFlags.Public)
                .SetValue(service, session, null);
        }

        private static string FakeJwt(string userId)
        {
            return FakeJwt(userId, TimeSpan.FromHours(1));
        }

        private static string FakeJwt(string userId, TimeSpan lifetime)
        {
            var payload = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
                "{\"uid\":\"" + userId + "\",\"usn\":\"tester\",\"exp\":" +
                DateTimeOffset.UtcNow.Add(lifetime).ToUnixTimeSeconds() + "}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "eyJhbGciOiJIUzI1NiJ9." + payload + ".sig";
        }

        private sealed class FakeFactory : ISocialClientFactory
        {
            public int CreateCalls { get; private set; }
            public Exception Failure { get; set; }
            public string LastGame { get; private set; }

            public UniTask<ISocialClient> CreateAndConnectAsync(
                NakamaSessionService session,
                Func<CancellationToken, UniTask<ISession>> sessionProvider,
                string game,
                string userId,
                IChatFilter filter,
                CancellationToken cancellationToken)
            {
                this.CreateCalls++;
                this.LastGame = game;
                if (this.Failure != null)
                {
                    return UniTask.FromException<ISocialClient>(this.Failure);
                }

                return UniTask.FromResult<ISocialClient>(new FakeClient());
            }
        }

        private sealed class RefreshingHttp : IHttpAdapter
        {
            private readonly string token;

            public RefreshingHttp(string token)
            {
                this.token = token;
            }

            public int RefreshCalls { get; private set; }

            public global::Nakama.ILogger Logger { get; set; }

            public TransientExceptionDelegate TransientExceptionDelegate => _ => false;

            public Task<string> SendAsync(
                string method,
                Uri uri,
                IDictionary<string, string> headers,
                byte[] body,
                int timeout,
                CancellationToken? cancellationToken)
            {
                if (uri.AbsolutePath.IndexOf("/session/refresh", StringComparison.Ordinal) >= 0)
                {
                    this.RefreshCalls++;
                    return Task.FromResult("{\"token\":\"" + this.token + "\",\"refresh_token\":\"" + this.token + "\"}");
                }

                throw new InvalidOperationException("unscripted Nakama request: " + method + " " + uri);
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
