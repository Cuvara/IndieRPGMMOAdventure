using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Nakama;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Moderation;

namespace Tests.Editor.Social
{
    /// <summary>
    /// The client half of <c>report_player</c> against the server contract in
    /// <c>backend/nakama/moderation/rpc_report.go</c>: the RPC id, the request keys and their
    /// escaping, the <c>report_id</c> reply, and how a refusal, an outage and a cancel surface.
    /// </summary>
    public sealed class ReportPlayerRpcTests
    {
        const string ReportId = "0123456789abcdef0123456789abcdef";

        // ---- the RPC id and the payload ------------------------------------------------

        [Test]
        public void RpcIdIsTheServerName()
        {
            Assert.AreEqual("report_player", ReportPlayerRpc.RpcId);
        }

        [Test]
        public void PayloadCarriesTheFiveServerKeysInOrder()
        {
            string payload = ReportPlayerRpc.BuildPayload("user-2", "spam", "sells gold", "channel-1", "message-1");

            Assert.AreEqual(
                "{\"target_user_id\":\"user-2\",\"reason\":\"spam\",\"note\":\"sells gold\"," +
                "\"channel_id\":\"channel-1\",\"message_id\":\"message-1\"}",
                payload);
        }

        [Test]
        public void NullOptionalFieldsAreWrittenAsEmptyStrings()
        {
            string payload = ReportPlayerRpc.BuildPayload("user-2", "cheating", null, null, null);

            Assert.AreEqual(
                "{\"target_user_id\":\"user-2\",\"reason\":\"cheating\",\"note\":\"\"," +
                "\"channel_id\":\"\",\"message_id\":\"\"}",
                payload);
        }

        [Test]
        public void FreeTextIsEscapedAsGoDecodesIt()
        {
            // Quote, backslash, newline, tab, carriage return and a raw control character: each
            // must leave the payload as a JSON escape, or the server answers "invalid
            // moderation payload" (gRPC 3) and the report is lost.
            string note = "he said \"gg\" \\ then\nleft\t\r\u0001";

            string payload = ReportPlayerRpc.BuildPayload("user-2", "other", note, "", "");

            StringAssert.Contains(
                "\"note\":\"he said \\\"gg\\\" \\\\ then\\nleft\\t\\r\\u0001\"",
                payload);
        }

        [Test]
        public void NonAsciiTextIsWrittenAsIs()
        {
            // Go's encoding/json reads raw UTF-8 in a string unchanged, so non-ASCII needs no
            // escape; the byte bounds are the server's concern, not the encoder's.
            // The note is built from escapes so this file stays ASCII: e-acute, a check mark,
            // and an emoji (a UTF-16 surrogate pair).
            const string note = "caf\u00e9 \u2713 \U0001F621";

            string payload = ReportPlayerRpc.BuildPayload("user-2", "offensive_name", note, "", "");

            StringAssert.Contains("\"note\":\"" + note + "\"", payload);
        }

        [Test]
        public void IdsAreEscapedToo()
        {
            string payload = ReportPlayerRpc.BuildPayload("a\"b", "spam", "", "c\\d", "e\nf");

            StringAssert.Contains("\"target_user_id\":\"a\\\"b\"", payload);
            StringAssert.Contains("\"channel_id\":\"c\\\\d\"", payload);
            StringAssert.Contains("\"message_id\":\"e\\nf\"", payload);
        }

        // ---- through the seam ----------------------------------------------------------

        [Test]
        public void ReportSendsThePayloadToReportPlayerAndReturnsTheReportId()
        {
            var rpc = new FakeRpc { Reply = "{\"report_id\":\"" + ReportId + "\"}" };
            var report = new ReportPlayerRpc(rpc);

            string id = report.ReportPlayerAsync("user-2", "harassment", "note", "channel-1", "message-1")
                .GetAwaiter().GetResult();

            Assert.AreEqual(ReportId, id);
            Assert.AreEqual(1, rpc.Calls.Count);
            Assert.AreEqual("report_player", rpc.Calls[0].RpcId);
            Assert.AreEqual(
                ReportPlayerRpc.BuildPayload("user-2", "harassment", "note", "channel-1", "message-1"),
                rpc.Calls[0].Payload);
        }

        [Test]
        public void UserIdComesFromTheSeam()
        {
            var report = new ReportPlayerRpc(new FakeRpc { UserId = "user-1" });

            Assert.AreEqual("user-1", report.UserId);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase("{\"report_id\":\"\"}")]
        [TestCase("{\"report_id\":42}")]
        public void ReplyWithoutReportIdIsAnInvalidOperation(string reply)
        {
            var report = new ReportPlayerRpc(new FakeRpc { Reply = reply });

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await report.ReportPlayerAsync("user-2", "spam", "", "", ""));
        }

        [TestCase(ModerationRpcException.InvalidArgument)]
        [TestCase(ModerationRpcException.RateLimited)]
        [TestCase(ModerationRpcException.Unauthenticated)]
        public void RefusalPassesThroughWithItsCode(int code)
        {
            var refusal = new ModerationRpcException(code, "refused");
            var report = new ReportPlayerRpc(new FakeRpc { Failure = refusal });

            var thrown = Assert.ThrowsAsync<ModerationRpcException>(async () =>
                await report.ReportPlayerAsync("user-2", "spam", "", "", ""));

            Assert.AreSame(refusal, thrown);
            Assert.AreEqual(code, thrown.GrpcCode);
        }

        [Test]
        public void CancelledBeforeTheCallSendsNothing()
        {
            var rpc = new FakeRpc { Reply = "{\"report_id\":\"" + ReportId + "\"}" };
            var report = new ReportPlayerRpc(rpc);
            var cancelled = new CancellationToken(true);

            Assert.CatchAsync<OperationCanceledException>(async () =>
                await report.ReportPlayerAsync("user-2", "spam", "", "", "", cancelled));

            Assert.AreEqual(0, rpc.Calls.Count);
        }

        [Test]
        public void CancelDuringTheCallStaysACancel()
        {
            var report = new ReportPlayerRpc(new FakeRpc { Failure = new OperationCanceledException() });

            var thrown = Assert.CatchAsync<OperationCanceledException>(async () =>
                await report.ReportPlayerAsync("user-2", "spam", "", "", ""));

            Assert.IsNotInstanceOf<ModerationRpcException>(thrown);
        }

        [Test]
        public void NullSeamIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new ReportPlayerRpc((IModerationRpc)null));
        }

        // ---- through the real Nakama SDK client ----------------------------------------

        [Test]
        public void NakamaCallRoutesToReportPlayerAndReturnsTheReportId()
        {
            var http = new ScriptedHttp(() => Task.FromResult(
                "{\"id\":\"report_player\",\"payload\":\"{\\\"report_id\\\":\\\"" + ReportId + "\\\"}\"}"));
            using (var nakama = AuthenticatedSession(http))
            {
                var report = new ReportPlayerRpc(nakama);

                string id = report.ReportPlayerAsync("user-2", "spam", "", "", "").GetAwaiter().GetResult();

                Assert.AreEqual(ReportId, id);
                Assert.AreEqual(1, http.RpcPaths.Count);
                StringAssert.EndsWith("/rpc/report_player", http.RpcPaths[0]);
                Assert.AreEqual("user-1", report.UserId);
            }
        }

        // The status pairs are Nakama's gRPC-gateway mapping: 3 -> 400, 8 -> 429, 16 -> 401.
        // The messages are the server's (errors.go), verbatim.
        [TestCase(400, ModerationRpcException.InvalidArgument, "invalid moderation argument: target_user_id")]
        [TestCase(429, ModerationRpcException.RateLimited, "rate limited")]
        [TestCase(401, ModerationRpcException.Unauthenticated, "session required")]
        public void NakamaRefusalSurfacesAsModerationRpcExceptionWithItsCode(int status, int code, string message)
        {
            var http = new ScriptedHttp(() => Task.FromException<string>(new ApiResponseException(status, message, code)));
            using (var nakama = AuthenticatedSession(http))
            {
                var report = new ReportPlayerRpc(nakama);

                var thrown = Assert.ThrowsAsync<ModerationRpcException>(async () =>
                    await report.ReportPlayerAsync("user-2", "spam", "", "", ""));

                Assert.AreEqual(code, thrown.GrpcCode);
                Assert.AreEqual(message, thrown.ServerMessage);
                Assert.IsInstanceOf<ApiResponseException>(thrown.InnerException);
            }
        }

        [Test]
        public void NakamaNetworkErrorIsAnInvalidOperation()
        {
            // Both Unity adapters report a network error as ApiResponseException with status -1.
            var http = new ScriptedHttp(() => Task.FromException<string>(new ApiResponseException("Cannot connect to destination host")));
            using (var nakama = AuthenticatedSession(http))
            {
                var report = new ReportPlayerRpc(nakama);

                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await report.ReportPlayerAsync("user-2", "spam", "", "", ""));
            }
        }

        [TestCase(500, 13, "internal error")]
        [TestCase(503, 14, "unavailable")]
        [TestCase(429, -1, "Too Many Requests")]
        [TestCase(408, -1, "Request Timeout")]
        public void NakamaOutageIsAnInvalidOperation(int status, int code, string message)
        {
            // A 5xx, a timeout, or a 4xx without a gRPC code (a proxy in front of Nakama): the
            // server may never have seen the report, so it is not a refusal.
            var http = new ScriptedHttp(() => Task.FromException<string>(new ApiResponseException(status, message, code)));
            using (var nakama = AuthenticatedSession(http))
            {
                var report = new ReportPlayerRpc(nakama);

                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await report.ReportPlayerAsync("user-2", "spam", "", "", ""));
            }
        }

        [Test]
        public void NakamaCancelDuringTheCallStaysACancel()
        {
            var http = new ScriptedHttp(() => Task.FromException<string>(new OperationCanceledException()));
            using (var nakama = AuthenticatedSession(http))
            {
                var report = new ReportPlayerRpc(nakama);

                var thrown = Assert.CatchAsync<OperationCanceledException>(async () =>
                    await report.ReportPlayerAsync("user-2", "spam", "", "", ""));

                Assert.IsNotInstanceOf<ModerationRpcException>(thrown);
            }
        }

        [Test]
        public void NakamaCancelledBeforeTheCallSendsNothing()
        {
            var http = new ScriptedHttp(() => Task.FromResult("{\"payload\":\"{}\"}"));
            using (var nakama = AuthenticatedSession(http))
            {
                var rpc = new NakamaModerationRpc(nakama);

                Assert.CatchAsync<OperationCanceledException>(async () =>
                    await rpc.CallAsync(ReportPlayerRpc.RpcId, "{}", new CancellationToken(true)));

                Assert.AreEqual(0, http.RpcPaths.Count);
            }
        }

        [Test]
        public void NakamaWithoutSessionIsAnInvalidOperation()
        {
            var http = new ScriptedHttp(() => Task.FromResult("{\"payload\":\"{}\"}"));
            using (var nakama = new NakamaSessionService(new NakamaSettings(), http))
            {
                var report = new ReportPlayerRpc(nakama);

                Assert.IsNull(report.UserId);
                Assert.ThrowsAsync<InvalidOperationException>(async () =>
                    await report.ReportPlayerAsync("user-2", "spam", "", "", ""));
                Assert.AreEqual(0, http.RpcPaths.Count);
            }
        }

        // ---- helpers -------------------------------------------------------------------

        static NakamaSessionService AuthenticatedSession(IHttpAdapter http)
        {
            var service = new NakamaSessionService(new NakamaSettings(), http);
            var token = FakeJwt("user-1");
            var session = global::Nakama.Session.Restore(token, token);
            typeof(NakamaSessionService)
                .GetProperty(nameof(NakamaSessionService.Session), BindingFlags.Instance | BindingFlags.Public)
                .SetValue(service, session, null);
            return service;
        }

        static string FakeJwt(string userId)
        {
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
                    "{\"uid\":\"" + userId + "\",\"usn\":\"tester\",\"exp\":" +
                    DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() + "}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "eyJhbGciOiJIUzI1NiJ9." + payload + ".sig";
        }

        sealed class FakeRpc : IModerationRpc
        {
            public readonly List<(string RpcId, string Payload)> Calls = new List<(string, string)>();

            public string Reply { get; set; }

            public Exception Failure { get; set; }

            public string UserId { get; set; }

            public UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
            {
                Calls.Add((rpcId, payload));
                return Failure != null
                    ? UniTask.FromException<string>(Failure)
                    : UniTask.FromResult(Reply);
            }
        }

        /// <summary>
        /// Nakama's HTTP transport with every RPC answered by one scripted outcome, so the
        /// exceptions a test provokes pass through the production SDK client.
        /// </summary>
        sealed class ScriptedHttp : IHttpAdapter
        {
            readonly Func<Task<string>> _rpcOutcome;

            public ScriptedHttp(Func<Task<string>> rpcOutcome)
            {
                _rpcOutcome = rpcOutcome;
            }

            public List<string> RpcPaths { get; } = new List<string>();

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
                if (uri.AbsolutePath.IndexOf("/rpc/", StringComparison.Ordinal) >= 0)
                {
                    RpcPaths.Add(uri.AbsolutePath);
                    return _rpcOutcome();
                }

                throw new InvalidOperationException("unscripted Nakama request: " + method + " " + uri);
            }
        }
    }
}
