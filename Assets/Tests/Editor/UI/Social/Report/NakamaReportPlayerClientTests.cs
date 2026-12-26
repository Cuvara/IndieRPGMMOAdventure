namespace Tests.Editor.UI.Social.Report
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI.Moderation;
    using Scripts.Nakama.Moderation;
    using Scripts.UI.Social.Report;

    /// <summary>
    /// <see cref="NakamaReportPlayerClient"/>, the report screen's adapter over
    /// <see cref="ReportPlayerRpc"/>: the request reaches the RPC unchanged, a moderation refusal
    /// maps to the screen's failure kind, and a cancel is never turned into a failure. The RPC runs
    /// over a scripted seam that completes synchronously.
    /// </summary>
    public sealed class NakamaReportPlayerClientTests
    {
        private const string ReportId = "0123456789abcdef0123456789abcdef";

        [Test]
        public void ReportAsync_SendsTheRequestUnchanged_AndReturnsTheReportId()
        {
            var rpc = new ScriptedModerationRpc { Reply = "{\"report_id\":\"" + ReportId + "\"}" };
            var request = new ReportPlayerRequest("user-b", "Bee", "harassment", "rude \"note\"", "chan-1", "msg-1");

            string id = Client(rpc).ReportAsync(request, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(id, Is.EqualTo(ReportId));
            Assert.That(rpc.Calls, Has.Count.EqualTo(1));
            Assert.That(rpc.Calls[0].RpcId, Is.EqualTo(ReportPlayerRpc.RpcId));
            Assert.That(
                rpc.Calls[0].Payload,
                Is.EqualTo(ReportPlayerRpc.BuildPayload("user-b", "harassment", "rude \"note\"", "chan-1", "msg-1")));
        }

        [Test]
        public void ReportAsync_NullRequest_Throws()
        {
            var client = Client(new ScriptedModerationRpc());

            Assert.Throws<ArgumentNullException>(() => client.ReportAsync(null, CancellationToken.None).GetAwaiter().GetResult());
        }

        [Test]
        public void UserId_IsTheRpcsUserId()
        {
            var client = Client(new ScriptedModerationRpc { UserId = "user-a" });

            Assert.That(client.UserId, Is.EqualTo("user-a"));
        }

        [TestCase(3, ReportPlayerFailure.InvalidArgument)]
        [TestCase(8, ReportPlayerFailure.RateLimited)]
        [TestCase(16, ReportPlayerFailure.Unauthenticated)]
        [TestCase(13, ReportPlayerFailure.Unavailable)]
        [TestCase(0, ReportPlayerFailure.Unavailable)]
        public void ToFailure_MapsTheGrpcCode(int grpcCode, ReportPlayerFailure expected)
        {
            Assert.That(NakamaReportPlayerClient.ToFailure(grpcCode), Is.EqualTo(expected));
        }

        [TestCase(3, ReportPlayerFailure.InvalidArgument)]
        [TestCase(8, ReportPlayerFailure.RateLimited)]
        [TestCase(16, ReportPlayerFailure.Unauthenticated)]
        [TestCase(14, ReportPlayerFailure.Unavailable)]
        public void ReportAsync_ModerationRefusal_BecomesReportPlayerException(int grpcCode, ReportPlayerFailure expected)
        {
            var refusal = new ModerationRpcException(grpcCode, "invalid moderation argument: note");
            var client = Client(new ScriptedModerationRpc { Failure = refusal });

            var thrown = Assert.Throws<ReportPlayerException>(() => Report(client));

            Assert.That(thrown.Failure, Is.EqualTo(expected));
            Assert.That(thrown.InnerException, Is.SameAs(refusal));
        }

        [Test]
        public void ReportAsync_InvalidOperation_BecomesUnavailable()
        {
            var unreachable = new InvalidOperationException("no session");
            var client = Client(new ScriptedModerationRpc { Failure = unreachable });

            var thrown = Assert.Throws<ReportPlayerException>(() => Report(client));

            Assert.That(thrown.Failure, Is.EqualTo(ReportPlayerFailure.Unavailable));
            Assert.That(thrown.InnerException, Is.SameAs(unreachable));
        }

        [Test]
        public void ReportAsync_ReplyWithoutReportId_BecomesUnavailable()
        {
            var client = Client(new ScriptedModerationRpc { Reply = "{}" });

            var thrown = Assert.Throws<ReportPlayerException>(() => Report(client));

            Assert.That(thrown.Failure, Is.EqualTo(ReportPlayerFailure.Unavailable));
        }

        [Test]
        public void ReportAsync_CancelledToken_PassesThroughAsCancellation()
        {
            var rpc = new ScriptedModerationRpc { Reply = "{\"report_id\":\"" + ReportId + "\"}" };
            var client = Client(rpc);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();

                Assert.Throws<OperationCanceledException>(
                    () => client.ReportAsync(Request(), cts.Token).GetAwaiter().GetResult());
            }

            Assert.That(rpc.Calls, Is.Empty, "the control: a cancelled call never reaches the server");
        }

        [Test]
        public void ReportAsync_CancelFromTheRpc_IsNotMapped()
        {
            var client = Client(new ScriptedModerationRpc { Failure = new OperationCanceledException() });

            Assert.Throws<OperationCanceledException>(() => Report(client));
        }

        [Test]
        public void ReportAsync_UnexpectedException_PassesThroughUnmapped()
        {
            var client = Client(new ScriptedModerationRpc { Failure = new FormatException("boom") });

            Assert.Throws<FormatException>(() => Report(client));
        }

        [Test]
        public void Map_ReturnsNull_ForNullAndCancelAndUnknownTypes()
        {
            Assert.That(NakamaReportPlayerClient.Map(null), Is.Null);
            Assert.That(NakamaReportPlayerClient.Map(new OperationCanceledException()), Is.Null);
            Assert.That(NakamaReportPlayerClient.Map(new System.Threading.Tasks.TaskCanceledException()), Is.Null);
            Assert.That(NakamaReportPlayerClient.Map(new FormatException()), Is.Null);
        }

        [Test]
        public void Map_ModerationRefusal_KeepsTheDiagnosticMessage()
        {
            var refusal = new ModerationRpcException(8, "slow down");

            var mapped = NakamaReportPlayerClient.Map(refusal);

            Assert.That(mapped.Failure, Is.EqualTo(ReportPlayerFailure.RateLimited));
            Assert.That(mapped.Message, Is.EqualTo(refusal.Message));
        }

        private static NakamaReportPlayerClient Client(IModerationRpc rpc)
        {
            return new NakamaReportPlayerClient(new ReportPlayerRpc(rpc));
        }

        private static ReportPlayerRequest Request()
        {
            return new ReportPlayerRequest("user-b", "Bee", "spam", string.Empty, string.Empty, string.Empty);
        }

        private static void Report(NakamaReportPlayerClient client)
        {
            client.ReportAsync(Request(), CancellationToken.None).GetAwaiter().GetResult();
        }

        /// <summary>An <see cref="IModerationRpc"/> that records each call and answers or fails as scripted.</summary>
        private sealed class ScriptedModerationRpc : IModerationRpc
        {
            public readonly List<(string RpcId, string Payload)> Calls = new List<(string RpcId, string Payload)>();

            public string Reply { get; set; } = "{}";

            public Exception Failure { get; set; }

            public string UserId { get; set; }

            public UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
            {
                this.Calls.Add((rpcId, payload));
                if (this.Failure != null) throw this.Failure;
                return UniTask.FromResult(this.Reply);
            }
        }
    }
}
