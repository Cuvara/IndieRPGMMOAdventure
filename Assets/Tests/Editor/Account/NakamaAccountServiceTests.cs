namespace Tests.Editor.Account
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.UI.Account;
    using AccountOperation = Scripts.DI.MainSceneInstaller.AccountOperation;
    using NakamaAccountService = Scripts.DI.MainSceneInstaller.NakamaAccountService;

    /// <summary>
    /// <see cref="MainSceneInstaller.NakamaAccountService"/>: the failure mapping from Nakama and
    /// the session service into <see cref="AccountFailure"/>, and the adapter over a
    /// <see cref="Scripts.Nakama.NakamaSessionService"/> on the scripted HTTP adapter. Nothing here
    /// reaches a network.
    /// </summary>
    public sealed class NakamaAccountServiceTests
    {
        private const string Email = "player@example.com";
        private const string Password = "correct-horse-battery";

        private static ApiResponseException Status(long statusCode, string message = "server message") =>
            new ApiResponseException(statusCode, message, -1);

        // ---- LinkEmail ----

        [Test]
        public void LinkEmail_409_MapsToEmailInUse()
        {
            AssertMaps(Status(409), AccountOperation.LinkEmail, AccountFailure.EmailInUse);
        }

        [Test]
        public void LinkEmail_400_MapsToInvalidInput()
        {
            AssertMaps(Status(400), AccountOperation.LinkEmail, AccountFailure.InvalidInput);
        }

        [Test]
        public void LinkEmail_401_MapsToNoSession_BecauseOnlyTheSessionTokenIsChecked()
        {
            AssertMaps(Status(401), AccountOperation.LinkEmail, AccountFailure.NoSession);
        }

        [Test]
        public void LinkEmail_InvalidOperation_MapsToNoSession()
        {
            AssertMaps(new InvalidOperationException("LinkEmailAsync needs a valid Nakama session"),
                AccountOperation.LinkEmail, AccountFailure.NoSession);
        }

        [Test]
        public void LinkEmail_ArgumentException_MapsToInvalidInput()
        {
            AssertMaps(new ArgumentException("Email is required.", "email"),
                AccountOperation.LinkEmail, AccountFailure.InvalidInput);
        }

        [TestCase(0L)]
        [TestCase(-1L)]
        [TestCase(408L)]
        [TestCase(500L)]
        [TestCase(503L)]
        public void LinkEmail_TransportOrServerStatus_MapsToNetwork(long statusCode)
        {
            AssertMaps(Status(statusCode), AccountOperation.LinkEmail, AccountFailure.Network);
        }

        [Test]
        public void LinkEmail_TransportExceptions_MapToNetwork()
        {
            AssertMaps(new TimeoutException(), AccountOperation.LinkEmail, AccountFailure.Network);
            AssertMaps(new System.Net.Http.HttpRequestException("connection refused"),
                AccountOperation.LinkEmail, AccountFailure.Network);
            AssertMaps(new System.Net.WebException("name not resolved"),
                AccountOperation.LinkEmail, AccountFailure.Network);
        }

        [Test]
        public void LinkEmail_UnlistedStatusOrException_MapsToUnknown()
        {
            AssertMaps(Status(429), AccountOperation.LinkEmail, AccountFailure.Unknown);
            AssertMaps(new FormatException(), AccountOperation.LinkEmail, AccountFailure.Unknown);
        }

        // ---- RecoverWithEmail ----

        [Test]
        public void RecoverWithEmail_404_MapsToUnknownAccount()
        {
            AssertMaps(Status(404), AccountOperation.RecoverWithEmail, AccountFailure.UnknownAccount);
        }

        [Test]
        public void RecoverWithEmail_401_MapsToWrongPassword()
        {
            AssertMaps(Status(401), AccountOperation.RecoverWithEmail, AccountFailure.WrongPassword);
        }

        [Test]
        public void RecoverWithEmail_400_MapsToInvalidInput()
        {
            AssertMaps(Status(400), AccountOperation.RecoverWithEmail, AccountFailure.InvalidInput);
        }

        [Test]
        public void RecoverWithEmail_500_MapsToNetwork()
        {
            AssertMaps(Status(500), AccountOperation.RecoverWithEmail, AccountFailure.Network);
        }

        // ---- GetRecoveryEmail ----

        [Test]
        public void GetRecoveryEmail_401_MapsToNoSession()
        {
            AssertMaps(Status(401), AccountOperation.GetRecoveryEmail, AccountFailure.NoSession);
        }

        // ---- The exception itself ----

        [Test]
        public void MapFailure_KeepsTheOriginalAsInner_AndPassesAnAccountExceptionThrough()
        {
            var original = Status(409);
            var mapped = NakamaAccountService.MapFailure(original, AccountOperation.LinkEmail);
            Assert.That(mapped.InnerException, Is.SameAs(original));

            var already = new AccountException(AccountFailure.WrongPassword);
            Assert.That(NakamaAccountService.MapFailure(already, AccountOperation.RecoverWithEmail), Is.SameAs(already));
        }

        [Test]
        public void MapFailure_Message_NeverContainsTheEmailOrPassword()
        {
            // A server or SDK message that echoes the credentials must not reach the
            // AccountException's own message, which an unobserved-exception reporter may log.
            var echoing = new Exception[]
            {
                Status(409, "email " + Email + " in use"),
                Status(401, "bad password " + Password),
                new ArgumentException("bad email " + Email),
                new InvalidOperationException("no session for " + Email),
                new TimeoutException("timed out with " + Password),
            };

            foreach (AccountOperation operation in Enum.GetValues(typeof(AccountOperation)))
            {
                foreach (var failure in echoing)
                {
                    var message = NakamaAccountService.MapFailure(failure, operation).Message;
                    Assert.That(message, Does.Not.Contain(Email), $"{operation} / {failure.GetType().Name}");
                    Assert.That(message, Does.Not.Contain(Password), $"{operation} / {failure.GetType().Name}");
                    Assert.That(message, Does.Contain(operation.ToString()));
                }
            }
        }

        // ---- The adapter over NakamaSessionService (scripted HTTP, no network) ----

        [Test]
        public async Task Adapter_WithoutSession_HasNoSession_AndReadMapsToNoSession()
        {
            using var nakama = new FakeNakamaHttp().NewService();
            var service = new NakamaAccountService(nakama);

            Assert.That(service.HasSession, Is.False);
            var failure = await CaptureAsync(() => service.GetRecoveryEmailAsync(CancellationToken.None));
            Assert.That(failure.Failure, Is.EqualTo(AccountFailure.NoSession));
        }

        [Test]
        public async Task Adapter_LinkEmail_WithoutSession_MapsToNoSession()
        {
            using var nakama = new FakeNakamaHttp().NewService();
            var service = new NakamaAccountService(nakama);

            var failure = await CaptureAsync(() => service.LinkEmailAsync(Email, Password, CancellationToken.None));
            Assert.That(failure.Failure, Is.EqualTo(AccountFailure.NoSession));
            Assert.That(failure.Message, Does.Not.Contain(Email).And.Not.Contain(Password));
        }

        [Test]
        public async Task Adapter_LinkEmail_EmptyEmail_MapsToInvalidInput()
        {
            using var nakama = new FakeNakamaHttp().NewService();
            var service = new NakamaAccountService(nakama);

            var failure = await CaptureAsync(() => service.LinkEmailAsync(string.Empty, Password, CancellationToken.None));
            Assert.That(failure.Failure, Is.EqualTo(AccountFailure.InvalidInput));
        }

        [Test]
        public async Task Adapter_RecoverWithEmail_EmptyPassword_MapsToInvalidInput_WithoutARequest()
        {
            var http = new FakeNakamaHttp();
            using var nakama = http.NewService();
            var service = new NakamaAccountService(nakama);

            var failure = await CaptureAsync(() => service.RecoverWithEmailAsync(Email, string.Empty, CancellationToken.None));
            Assert.That(failure.Failure, Is.EqualTo(AccountFailure.InvalidInput));
            Assert.That(http.AuthCalls, Is.Zero);
        }

        [Test]
        public async Task Adapter_WithSession_ReadsTheLinkedEmail_OrNullForADeviceOnlyAccount()
        {
            var http = new FakeNakamaHttp()
                .ThenAccount("{\"email\":\"" + Email + "\"}")
                .ThenAccount("{}");
            using var nakama = http.NewService();
            await nakama.AuthenticateDeviceAsync();
            var service = new NakamaAccountService(nakama);

            Assert.That(service.HasSession, Is.True);
            Assert.That(await service.GetRecoveryEmailAsync(CancellationToken.None), Is.EqualTo(Email));
            Assert.That(await service.GetRecoveryEmailAsync(CancellationToken.None), Is.Null);
            Assert.That(http.AccountCalls, Is.EqualTo(2));
        }

        [Test]
        public void Adapter_CancelledToken_PassesThroughAsCancellation()
        {
            using var nakama = new FakeNakamaHttp().NewService();
            var service = new NakamaAccountService(nakama);
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            // Valid credentials, so the session service reaches its cancellation check before any
            // request; the adapter must not turn that into an AccountException.
            Assert.CatchAsync<OperationCanceledException>(
                async () => await service.RecoverWithEmailAsync(Email, Password, cancelled.Token));
        }

        private static void AssertMaps(Exception exception, AccountOperation operation, AccountFailure expected)
        {
            var mapped = NakamaAccountService.MapFailure(exception, operation);
            Assert.That(mapped, Is.Not.Null);
            Assert.That(mapped.Failure, Is.EqualTo(expected), $"{exception.GetType().Name} on {operation}");
        }

        private static async Task<AccountException> CaptureAsync(Func<Task> call)
        {
            try
            {
                await call();
            }
            catch (AccountException exception)
            {
                return exception;
            }

            Assert.Fail("Expected an AccountException.");
            return null;
        }
    }
}
