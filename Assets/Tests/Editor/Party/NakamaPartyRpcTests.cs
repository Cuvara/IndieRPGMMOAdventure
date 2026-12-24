using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Nakama;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Social;
using UnityEngine.TestTools;

namespace Tests.Editor.Party
{
    /// <summary>
    /// <see cref="NakamaPartyRpc"/> through a real Nakama <c>Nakama.Client</c> over a scripted
    /// <see cref="IHttpAdapter"/>: what reaches the wire, and how each kind of failure is
    /// reported.
    /// </summary>
    /// <remarks>
    /// The point of these is the split between "the server refused" (<see cref="PartyException"/>)
    /// and "the call never got an answer" (<see cref="InvalidOperationException"/>). Both Unity
    /// adapters raise <see cref="ApiResponseException"/> for both, so the split is on the HTTP
    /// status the exception carries.
    /// </remarks>
    public sealed class NakamaPartyRpcTests
    {
        const string UserId = "user-1";

        [UnityTest]
        public IEnumerator Success_PostsToTheRpcPath_AndReturnsThePayload() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().Then("{\"id\":\"party_create\",\"payload\":\"{\\\"party_id\\\":\\\"p1\\\"}\"}");
            using (var nakama = Authenticated(http))
            {
                var rpc = new NakamaPartyRpc(nakama);

                var payload = await rpc.CallAsync("party_create", "{}", CancellationToken.None);

                Assert.That(payload, Is.EqualTo("{\"party_id\":\"p1\"}"));
                Assert.That(http.Paths, Has.Count.EqualTo(1));
                StringAssert.EndsWith("/v2/rpc/party_create", http.Paths[0]);
            }
        });

        [Test]
        public void UserId_ComesFromTheSession()
        {
            using (var nakama = new NakamaSessionService(new NakamaSettings(), new ScriptedHttp()))
            {
                var rpc = new NakamaPartyRpc(nakama);
                Assert.That(rpc.UserId, Is.Null, "no session yet");

                SetSession(nakama, global::Nakama.Session.Restore(FakeJwt(UserId), FakeJwt(UserId)));
                Assert.That(rpc.UserId, Is.EqualTo(UserId));
            }
        }

        [UnityTest]
        public IEnumerator ClientError_IsARefusal_CarryingTheServerMessageAndCode() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(400, "party is full", 9));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_join");

                Assert.That(ex, Is.TypeOf<PartyException>());
                StringAssert.Contains("party is full", ex.Message);
                StringAssert.Contains("party_join", ex.Message, "the diagnostic names the RPC");
                Assert.That(((PartyException)ex).ServerMessage, Is.EqualTo("party is full"), "the server's text alone");
                Assert.That(((PartyException)ex).GrpcStatusCode, Is.EqualTo(9));
                Assert.That(ex.InnerException, Is.TypeOf<ApiResponseException>());
            }
        });

        [UnityTest]
        public IEnumerator NotFound_IsARefusal() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(404, "party not found", 5));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_get");

                Assert.That(ex, Is.TypeOf<PartyException>());
                Assert.That(((PartyException)ex).GrpcStatusCode, Is.EqualTo(5));
            }
        });

        [UnityTest]
        public IEnumerator ExpiredSession_401_IsNotARefusal() => UniTask.ToCoroutine(async () =>
        {
            // An expired or rejected session says nothing about the party: re-authenticate and retry.
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(401, "Auth token invalid", 16));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_join");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator RequestTimeout_408_IsNotARefusal() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(408, "Request Timeout", -1));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_join");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator RateLimited_429_IsNotARefusal() => UniTask.ToCoroutine(async () =>
        {
            // A rate limit is the retryable kind, not a game rule.
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(429, "Too Many Requests", 8));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator NetworkError_WithNoStatus_IsATransportFailure() => UniTask.ToCoroutine(async () =>
        {
            // What both Unity adapters raise for a network error: the error text alone.
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException("Cannot connect to destination host"));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator ServerError_IsATransportFailure() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().ThenThrow(new ApiResponseException(503, "Service Unavailable", -1));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator HttpFailure_IsATransportFailure() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp().ThenThrow(new HttpRequestException("Wi-Fi hand-off"));
            using (var nakama = Authenticated(http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
            }
        });

        [UnityTest]
        public IEnumerator NoSession_IsAnInvalidOperation_AndSendsNothing() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp();
            using (var nakama = new NakamaSessionService(new NakamaSettings(), http))
            {
                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create");

                Assert.That(ex, Is.TypeOf<InvalidOperationException>());
                Assert.That(http.Paths, Is.Empty);
            }
        });

        [UnityTest]
        public IEnumerator CancelBeforeTheCall_IsOperationCanceled_AndSendsNothing() => UniTask.ToCoroutine(async () =>
        {
            var http = new ScriptedHttp();
            using (var nakama = Authenticated(http))
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();

                var ex = await Capture(new NakamaPartyRpc(nakama), "party_create", cts.Token);

                Assert.That(ex, Is.InstanceOf<OperationCanceledException>());
                Assert.That(http.Paths, Is.Empty);
            }
        });

        [Test]
        public void NullSessionService_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new NakamaPartyRpc(null));
            Assert.Throws<ArgumentNullException>(() => new PartyService((NakamaSessionService)null));
        }

        // ---- helpers ------------------------------------------------------------------------

        static async UniTask<Exception> Capture(IPartyRpc rpc, string rpcId, CancellationToken ct = default)
        {
            try
            {
                await rpc.CallAsync(rpcId, "{}", ct);
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        // The session is set directly rather than through AuthenticateDeviceAsync, which would
        // also persist tokens into PlayerPrefs.
        static NakamaSessionService Authenticated(ScriptedHttp http)
        {
            var nakama = new NakamaSessionService(new NakamaSettings(), http);
            SetSession(nakama, global::Nakama.Session.Restore(FakeJwt(UserId), FakeJwt(UserId)));
            return nakama;
        }

        static void SetSession(NakamaSessionService service, ISession session)
        {
            typeof(NakamaSessionService)
                .GetProperty(nameof(NakamaSessionService.Session), BindingFlags.Instance | BindingFlags.Public)
                .SetValue(service, session, null);
        }

        static string FakeJwt(string userId)
        {
            var payload = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
                    "{\"uid\":\"" + userId + "\",\"usn\":\"tester\",\"exp\":" +
                    DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() + "}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "eyJhbGciOiJIUzI1NiJ9." + payload + ".sig";
        }

        /// <summary>Answers each request from a script and records its path. Never retries.</summary>
        sealed class ScriptedHttp : IHttpAdapter
        {
            readonly Queue<Func<Task<string>>> _script = new Queue<Func<Task<string>>>();

            public List<string> Paths { get; } = new List<string>();

            public ILogger Logger { get; set; }

            public TransientExceptionDelegate TransientExceptionDelegate => _ => false;

            public ScriptedHttp Then(string body)
            {
                _script.Enqueue(() => Task.FromResult(body));
                return this;
            }

            public ScriptedHttp ThenThrow(Exception ex)
            {
                _script.Enqueue(() => Task.FromException<string>(ex));
                return this;
            }

            public Task<string> SendAsync(
                string method,
                Uri uri,
                IDictionary<string, string> headers,
                byte[] body,
                int timeout,
                CancellationToken? cancellationToken)
            {
                Paths.Add(uri.AbsolutePath);
                if (_script.Count == 0)
                {
                    throw new InvalidOperationException("unscripted Nakama request: " + method + " " + uri);
                }
                return _script.Dequeue()();
            }
        }
    }
}
