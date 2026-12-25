namespace Tests.Editor.Account
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Account;

    /// <summary>
    /// <see cref="SecureAccountViewModel"/> against <see cref="FakeAccountService"/>, whose
    /// requests stay pending until the test settles them.
    /// </summary>
    /// <remarks>
    /// The load runs through the internal <c>LoadAsync</c> and the Link command through
    /// <c>AsyncUICommand.ExecuteAsync</c>, both with a test-owned token that stands for the
    /// popup's lifetime; <c>ClosePopup</c> is replaced, so no navigator is needed. The
    /// synchronization context is cleared so the fake's completions resume the ViewModel inline.
    /// </remarks>
    public sealed class SecureAccountViewModelTests
    {
        private const string Address = "player@example.com";
        private const string Secret = "correct horse";

        private SynchronizationContext saved;
        private FakeAccountService service;
        private SecureAccountViewModel viewModel;
        private CancellationTokenSource lifetime;
        private int closes;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new FakeAccountService();
            this.lifetime = new CancellationTokenSource();
            this.closes = 0;
            this.viewModel = new SecureAccountViewModel(this.service);
            this.viewModel.ClosePopup = () => ++this.closes;
        }

        [TearDown]
        public void TearDown()
        {
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        /// <summary>Loads a device-only account, the state in which Link is enabled.</summary>
        private void LoadDeviceOnly()
        {
            var load = this.viewModel.LoadAsync(this.lifetime.Token);
            this.service.RecoveryEmail.SetResult(null);
            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded));
        }

        private UniTask StartLink(string email = Address, string password = Secret)
        {
            this.viewModel.Email = email;
            this.viewModel.Password = password;
            return this.viewModel.Link.ExecuteAsync(this.lifetime.Token);
        }

        // ---- Load ----

        [Test]
        public void Load_AlreadyLinked_ShowsTheLinkedEmail_AndDisablesLink()
        {
            var load = this.viewModel.LoadAsync(this.lifetime.Token);
            Assert.That(this.service.RecoveryEmailCalls, Is.EqualTo(1));
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Link.CanExecute, Is.False, "nothing to link until the state is known");

            this.service.RecoveryEmail.SetResult("linked@example.com");

            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Linked, Is.True);
            Assert.That(this.viewModel.Status, Does.Contain("linked@example.com"));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Link.CanExecute, Is.False);
            Assert.That(this.viewModel.CanEdit, Is.False);

            _ = this.StartLink();
            Assert.That(this.service.LinkCalls, Is.Zero, "an already-linked account is never linked again");
        }

        [Test]
        public void Load_DeviceOnly_EnablesLink()
        {
            this.LoadDeviceOnly();

            Assert.That(this.viewModel.Linked, Is.False);
            Assert.That(this.viewModel.Status, Is.EqualTo(SecureAccountViewModel.NotSecuredStatus));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Link.CanExecute, Is.True);
            Assert.That(this.viewModel.CanEdit, Is.True);
        }

        [Test]
        public void Load_NoSession_ShowsTheNoSessionWording_AndDisablesLink_WithoutCallingTheService()
        {
            this.service.Session = false;

            var load = this.viewModel.LoadAsync(this.lifetime.Token);

            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.service.RecoveryEmailCalls, Is.Zero);
            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.NoSession));
            Assert.That(this.viewModel.Link.CanExecute, Is.False);
            Assert.That(this.viewModel.Linked, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Load_NoSessionFailure_ShowsTheNoSessionWording_AndDisablesLink()
        {
            var load = this.viewModel.LoadAsync(this.lifetime.Token);
            this.service.RecoveryEmail.SetException(new AccountException(AccountFailure.NoSession));

            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded), "the failure is handled, not rethrown");
            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.NoSession));
            Assert.That(this.viewModel.Link.CanExecute, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Load_NetworkFailure_ShowsTheWording_AndLeavesLinkDisabled()
        {
            _ = this.viewModel.LoadAsync(this.lifetime.Token);
            this.service.RecoveryEmail.SetException(new AccountException(AccountFailure.Network));

            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.Network));
            Assert.That(this.viewModel.Link.CanExecute, Is.False, "the state is unknown");
            Assert.That(this.viewModel.Busy, Is.False);
        }

        // ---- Link ----

        [Test]
        public void Link_Success_SetsLinked_SendsTheTrimmedEmail_AndClearsThePassword()
        {
            this.LoadDeviceOnly();

            var run = this.StartLink("  " + Address + " ", Secret);
            Assert.That(this.service.LinkCalls, Is.EqualTo(1));
            Assert.That(this.service.LastEmail, Is.EqualTo(Address));
            Assert.That(this.service.LastPassword, Is.EqualTo(Secret), "the password is sent as typed");
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Link.CanExecute, Is.False);

            this.service.Link.SetResult(true);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Linked, Is.True);
            Assert.That(this.viewModel.Password, Is.Empty);
            Assert.That(this.viewModel.Status, Does.StartWith("Account secured"));
            Assert.That(this.viewModel.Status, Does.Contain(Address));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Link.CanExecute, Is.False, "a linked account cannot link again");
        }

        [Test]
        public void Link_EmailInUse_ShowsTheWording_AndStaysUnlinked()
        {
            this.LoadDeviceOnly();

            var run = this.StartLink();
            this.service.Link.SetException(new AccountException(AccountFailure.EmailInUse));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded), "the failure is handled, not rethrown");
            Assert.That(this.viewModel.Error, Is.EqualTo("That email is already in use."));
            Assert.That(this.viewModel.Linked, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Link.CanExecute, Is.True, "the player can try another email");
            Assert.That(this.viewModel.Status, Is.EqualTo(SecureAccountViewModel.NotSecuredStatus));
        }

        [Test]
        public void Link_UnexpectedException_ShowsTheUnknownWording_NeverItsMessage()
        {
            this.LoadDeviceOnly();

            _ = this.StartLink();
            this.service.Link.SetException(new InvalidOperationException("raw backend text"));

            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.Unknown));
            Assert.That(this.viewModel.Linked, Is.False);
        }

        [Test]
        public void Link_NoSessionFailure_ShowsTheNoSessionWording_AndDisablesLink()
        {
            this.LoadDeviceOnly();

            _ = this.StartLink();
            this.service.Link.SetException(new AccountException(AccountFailure.NoSession));

            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.NoSession));
            Assert.That(this.viewModel.Link.CanExecute, Is.False);
        }

        [TestCase("not-an-email", Secret, CredentialRules.InvalidEmail)]
        [TestCase("", Secret, CredentialRules.InvalidEmail)]
        [TestCase("a@b.cd", Secret, CredentialRules.EmailLength)]
        [TestCase(Address, "1234567", CredentialRules.PasswordTooShort)]
        [TestCase(Address, "", CredentialRules.PasswordTooShort)]
        public void Link_InvalidInput_SetsTheErrorLocally_AndNeverCallsTheService(string email, string password, string expected)
        {
            this.LoadDeviceOnly();

            var run = this.StartLink(email, password);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.service.LinkCalls, Is.Zero);
            Assert.That(this.viewModel.Error, Is.EqualTo(expected));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Linked, Is.False);
        }

        [Test]
        public void Link_Retry_ClearsThePreviousError()
        {
            this.LoadDeviceOnly();
            _ = this.StartLink("bad", Secret);
            Assert.That(this.viewModel.Error, Is.Not.Empty);

            _ = this.StartLink();
            Assert.That(this.viewModel.Error, Is.Empty, "a new attempt clears the previous error");
            Assert.That(this.service.LinkCalls, Is.EqualTo(1));
        }

        // ---- Cancellation ----

        [Test]
        public void Cancel_MidLink_SetsNoError_AndStaysUnlinked()
        {
            this.LoadDeviceOnly();
            var run = this.StartLink();
            Assert.That(this.viewModel.Busy, Is.True);

            this.lifetime.Cancel();

            Assert.That(this.service.Link.Task.IsCanceled, Is.True, "the fake saw the popup's token");
            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Linked, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Cancel_ThenALateSuccess_ChangesNothing()
        {
            this.service.IgnoreCancellation = true;
            this.LoadDeviceOnly();
            _ = this.StartLink();

            this.lifetime.Cancel();
            this.service.Link.SetResult(true);

            Assert.That(this.viewModel.Linked, Is.False);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Cancel_MidLoad_SetsNoError()
        {
            var load = this.viewModel.LoadAsync(this.lifetime.Token);
            this.lifetime.Cancel();

            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Link.CanExecute, Is.False);
        }

        // ---- Credentials never leak ----

        [Test]
        public void Credentials_NeverAppearInErrorOrStatus_OnFailure()
        {
            this.LoadDeviceOnly();
            _ = this.StartLink();
            this.service.Link.SetException(new AccountException(AccountFailure.WrongPassword));

            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.WrongPassword));
            Assert.That(this.viewModel.Error, Does.Not.Contain(Secret));
            Assert.That(this.viewModel.Error, Does.Not.Contain(Address));
            Assert.That(this.viewModel.Status, Does.Not.Contain(Secret));
        }

        [Test]
        public void AccountException_MessageNeverCarriesTheCredentials_ByDefault()
        {
            var exception = new AccountException(AccountFailure.EmailInUse);
            Assert.That(exception.Message, Does.Contain(nameof(AccountFailure.EmailInUse)));
            Assert.That(exception.Failure, Is.EqualTo(AccountFailure.EmailInUse));
        }

        // ---- Close ----

        [Test]
        public void CloseCommand_ClosesThePopup()
        {
            Assert.That(this.viewModel.CloseCommand.CanExecute, Is.True);
            this.viewModel.CloseCommand.Execute();
            Assert.That(this.closes, Is.EqualTo(1));
        }

        // ---- Wording ----

        [TestCase(AccountFailure.UnknownAccount, "No account found for that email.")]
        [TestCase(AccountFailure.EmailInUse, "That email is already in use.")]
        [TestCase(AccountFailure.WrongPassword, "Wrong email or password.")]
        [TestCase(AccountFailure.NoSession, "Sign in before securing your account.")]
        [TestCase(AccountFailure.Network, "Could not reach the server. Try again.")]
        [TestCase(AccountFailure.Unknown, "Something went wrong. Try again.")]
        public void Messages_MatchTheDocumentedWording(AccountFailure failure, string expected)
        {
            Assert.That(AccountMessages.For(failure), Is.EqualTo(expected));
            Assert.That(AccountMessages.For(new AccountException(failure)), Is.EqualTo(expected));
        }
    }
}
