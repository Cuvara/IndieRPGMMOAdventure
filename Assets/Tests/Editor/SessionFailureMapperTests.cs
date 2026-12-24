namespace Tests.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Protocol;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Session;

    /// <summary>
    /// The join-failure path for a Shared.GameLogic mismatch: the game server refuses a build it
    /// does not run, Netcode names it <see cref="NetworkException.IsSglVersionMismatch"/>, and the
    /// player is told to update, without a Retry that could only repeat the refusal.
    /// </summary>
    public sealed class SessionFailureMapperTests
    {
        private const string ClientId = "sgl1-sha256:aaaa";
        private const string ServerId = "sgl1-sha256:bbbb";
        private const string ExpectedMessage = "Your game version is out of date. Please update your client.";

        // The same exception Netcode throws for the refusal (GameSessionClient, SglIdCheck.Refusal).
        private static NetworkException Mismatch() => new NetworkException(
            "game server refused the join: client " + ClientId + ", server " + ServerId + "; update the client",
            KickReasons.SglVersionMismatch,
            ClientId,
            ServerId);

        private const string ClientContract = "0.2";
        private const string ServerContract = "0.1";

        // The gateway's enter_world refusal (Netcode v0.54.0): both contracts and the client SGL id.
        private static NetworkException EngineMismatch() => new NetworkException(
            "gateway refused the join: client engine contract " + ClientContract + ", server " + ServerContract,
            KickReasons.EngineContractMismatch,
            ClientId,
            string.Empty,
            ClientContract,
            ServerContract);

        // The gateway's enter_world SGL refusal: same error string, plus the contracts.
        private static NetworkException GatewaySglMismatch() => new NetworkException(
            "gateway refused the join: client " + ClientId + ", server " + ServerId + "; update the client",
            KickReasons.SglVersionMismatch,
            ClientId,
            ServerId,
            ClientContract,
            ServerContract);

        private static SessionRecovery Recovery() =>
            new SessionRecovery(_ => Task.FromResult(new MainSessionFlow()), SessionFailureMapper.Describe);

        [Test]
        public void UpdateMessage_IsTheAgreedText()
        {
            Assert.That(SessionFailureMapper.UpdateClientMessage, Is.EqualTo(ExpectedMessage));
        }

        [Test]
        public void SglVersionMismatch_MapsToTheUpdateMessage_WithoutRetry()
        {
            var failure = SessionFailureMapper.Describe(Mismatch());

            Assert.That(failure.Message, Is.EqualTo(ExpectedMessage));
            Assert.That(failure.CanRetry, Is.False);
        }

        [Test]
        public void SglVersionMismatch_WrappedByAnExhaustedReconnect_StillMapsToTheUpdateMessage()
        {
            var exhausted = new ReconnectExhaustedException(
                "reconnect refused permanently after 1 attempt(s)", 1, TimeSpan.FromSeconds(1), Mismatch());

            var failure = SessionFailureMapper.Describe(exhausted);

            Assert.That(failure.Message, Is.EqualTo(ExpectedMessage));
            Assert.That(failure.CanRetry, Is.False);
        }

        [Test]
        public void OtherNetworkFailure_KeepsItsOwnMessage_AndRetry()
        {
            var other = new NetworkException("game server refused the join: map_full", "map_full");

            var failure = SessionFailureMapper.Describe(other);

            Assert.That(failure.Message, Is.EqualTo("game server refused the join: map_full"));
            Assert.That(failure.CanRetry, Is.True);
            Assert.That(SessionFailureMapper.Describe(new InvalidOperationException("gateway said no")).Message,
                Is.EqualTo("gateway said no"));
        }

        [Test]
        public void ARefusalOfAnotherKind_IsNotTakenForAMismatch()
        {
            var other = new NetworkException(
                "protocol", KickReasons.ProtocolVersionMismatch, ClientId, ServerId);

            Assert.That(SessionFailureMapper.FindSglMismatch(other), Is.Null);
            Assert.That(SessionFailureMapper.Describe(other).Message, Is.EqualTo("protocol"));
        }

        [Test]
        public void Recovery_Failed_ShowsTheUpdateMessage_AndOffersNoRetry()
        {
            var recovery = Recovery();

            recovery.Failed(Mismatch());

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.Cause, Is.EqualTo(ExpectedMessage));
            Assert.That(recovery.Status.CanRetry, Is.False);
            Assert.That(recovery.Status.Caption, Is.EqualTo("Disconnected: " + ExpectedMessage));
        }

        [Test]
        public void Recovery_Failed_WithAnOrdinaryException_KeepsTheTextAndRetry()
        {
            var recovery = Recovery();

            recovery.Failed(new InvalidOperationException("gateway said no"));

            Assert.That(recovery.Status.Cause, Is.EqualTo("gateway said no"));
            Assert.That(recovery.Status.CanRetry, Is.True);
        }

        [Test]
        public void Recovery_WithoutAMapping_KeepsTheExceptionMessage()
        {
            var recovery = new SessionRecovery(_ => Task.FromResult(new MainSessionFlow()));

            recovery.Failed(Mismatch());

            Assert.That(recovery.Status.Cause, Is.EqualTo(Mismatch().Message));
            Assert.That(recovery.Status.CanRetry, Is.True);
        }

        [Test]
        public void FailedFirstConnect_FlowFinished_ShowsTheUpdateMessage()
        {
            var endpoint = new RefusingEndpoint(Mismatch());
            var recovery = Recovery();
            var flow = new MainSessionFlow();
            flow.RunAsync(endpoint, "dev", "map_01", false, null, null, _ => { }, _ => { }, CancellationToken.None)
                .GetAwaiter().GetResult();

            recovery.FlowFinished(flow);

            Assert.That(flow.CurrentPhase, Is.EqualTo(MainSessionFlow.Phase.Failed));
            Assert.That(recovery.Status.Cause, Is.EqualTo(ExpectedMessage));
            Assert.That(recovery.Status.CanRetry, Is.False);
        }

        [Test]
        public void LogSglMismatch_WritesOneErrorLine_NamingBothIds()
        {
            var lines = new List<string>();

            var logged = SessionFailureMapper.LogSglMismatch(Mismatch(), lines.Add);

            Assert.That(logged, Is.True);
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.StartWith("[DOTSNet] SGL version mismatch: "));
            Assert.That(lines[0], Does.Contain("client=" + ClientId));
            Assert.That(lines[0], Does.Contain("server=" + ServerId));
        }

        [Test]
        public void LogSglMismatch_StaysSilent_ForAnythingElse()
        {
            var lines = new List<string>();

            Assert.That(SessionFailureMapper.LogSglMismatch(new NetworkException("map_full", "map_full"), lines.Add), Is.False);
            Assert.That(SessionFailureMapper.LogSglMismatch(null, lines.Add), Is.False);
            Assert.That(lines, Is.Empty);
        }

        [Test]
        public void LogSglMismatch_NamesAnEmptyServerId()
        {
            var lines = new List<string>();
            var noEcho = new NetworkException("refused", KickReasons.SglVersionMismatch, ClientId, string.Empty);

            SessionFailureMapper.LogSglMismatch(noEcho, lines.Add);

            Assert.That(lines[0], Does.Contain("server=(none)"));
        }

        [Test]
        public void EngineContractMismatch_MapsToTheUpdateMessage_WithoutRetry()
        {
            var failure = SessionFailureMapper.Describe(EngineMismatch());

            Assert.That(failure.Message, Is.EqualTo(ExpectedMessage));
            Assert.That(failure.CanRetry, Is.False);
        }

        [Test]
        public void EngineContractMismatch_WrappedByAnExhaustedReconnect_StillMapsToTheUpdateMessage()
        {
            var exhausted = new ReconnectExhaustedException(
                "reconnect refused permanently after 1 attempt(s)", 1, TimeSpan.FromSeconds(1), EngineMismatch());

            var failure = SessionFailureMapper.Describe(exhausted);

            Assert.That(failure.Message, Is.EqualTo(ExpectedMessage));
            Assert.That(failure.CanRetry, Is.False);
        }

        [Test]
        public void GatewaySglVersionMismatch_MapsToTheUpdateMessage_WithoutRetry()
        {
            var failure = SessionFailureMapper.Describe(GatewaySglMismatch());

            Assert.That(failure.Message, Is.EqualTo(ExpectedMessage));
            Assert.That(failure.CanRetry, Is.False);
        }

        [Test]
        public void FindSglMismatch_DoesNotTakeAnEngineContractRefusalForAnSglOne()
        {
            Assert.That(SessionFailureMapper.FindSglMismatch(EngineMismatch()), Is.Null);
            Assert.That(SessionFailureMapper.FindBuildMismatch(EngineMismatch()), Is.Not.Null);
            Assert.That(SessionFailureMapper.FindBuildMismatch(GatewaySglMismatch()), Is.Not.Null);
        }

        [Test]
        public void Recovery_Failed_WithAnEngineContractMismatch_ShowsTheUpdateMessage_AndOffersNoRetry()
        {
            var recovery = Recovery();

            recovery.Failed(EngineMismatch());

            Assert.That(recovery.Status.Kind, Is.EqualTo(SessionStatusKind.Ended));
            Assert.That(recovery.Status.Cause, Is.EqualTo(ExpectedMessage));
            Assert.That(recovery.Status.CanRetry, Is.False);
        }

        [Test]
        public void LogSglMismatch_ForAnEngineContractMismatch_WritesOneLine_NamingBothContracts()
        {
            var lines = new List<string>();

            var logged = SessionFailureMapper.LogSglMismatch(EngineMismatch(), lines.Add);

            Assert.That(logged, Is.True);
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.StartWith("[DOTSNet] Engine contract mismatch: "));
            Assert.That(lines[0], Does.Contain("client=" + ClientContract));
            Assert.That(lines[0], Does.Contain("server=" + ServerContract));
            Assert.That(lines[0], Does.Contain(ClientId));
        }

        [Test]
        public void LogSglMismatch_NamesAnEmptyServerEngineContract()
        {
            var lines = new List<string>();
            var noEcho = new NetworkException(
                "refused", KickReasons.EngineContractMismatch, ClientId, string.Empty, ClientContract, string.Empty);

            SessionFailureMapper.LogSglMismatch(noEcho, lines.Add);

            Assert.That(lines[0], Does.Contain("server=(none)"));
        }

        [Test]
        public void LogSglMismatch_ForAGatewaySglMismatch_KeepsTheSglLine()
        {
            var lines = new List<string>();

            SessionFailureMapper.LogSglMismatch(GatewaySglMismatch(), lines.Add);

            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0], Does.StartWith("[DOTSNet] SGL version mismatch: "));
            Assert.That(lines[0], Does.Contain("client=" + ClientId));
            Assert.That(lines[0], Does.Contain("server=" + ServerId));
        }

        /// <summary>An endpoint whose connect step is refused with a given exception.</summary>
        private sealed class RefusingEndpoint : MainSessionFlow.IEndpoint
        {
            private readonly Exception refusal;

            public RefusingEndpoint(Exception refusal) => this.refusal = refusal;

            public string UserId { get; private set; } = string.Empty;

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken cancellationToken) =>
                Task.FromResult(CharacterChoice.Default);

            public Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken cancellationToken)
            {
                this.UserId = "user-1";
                return Task.FromResult(this.UserId);
            }

            public Task ConnectAsync(string mapId, CancellationToken cancellationToken) =>
                Task.FromException(this.refusal);

            public Task<string> EnsurePartyAsync(bool create, string partyIdToJoin, CancellationToken cancellationToken) =>
                Task.FromResult("party-1");

            public Task ConnectToDungeonAsync(string contentId, string partyId, CancellationToken cancellationToken) =>
                Task.FromException(this.refusal);
        }
    }
}
