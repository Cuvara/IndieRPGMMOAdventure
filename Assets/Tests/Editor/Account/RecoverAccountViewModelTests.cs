namespace Tests.Editor.Account
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Account;
    using Scripts.UI.Login;

    /// <summary>
    /// <see cref="RecoverAccountViewModel"/> against <see cref="FakeAccountService"/>, whose
    /// requests stay pending until the test settles them, and the <see cref="LoginGate"/> it
    /// completes.
    /// </summary>
    /// <remarks>
    /// The Recover command runs through <c>AsyncUICommand.ExecuteAsync</c> with a test-owned
    /// token that stands for the screen's lifetime; <c>PopScreens</c> and <c>PopSelf</c> are
    /// replaced, so no navigator is needed. The synchronization context is cleared so the fake's
    /// completions resume the ViewModel inline, on the test thread.
    /// </remarks>
    public sealed class RecoverAccountViewModelTests
    {
        private const string Address = "player@example.com";
        private const string Secret = "correct horse";

        private SynchronizationContext saved;
        private FakeAccountService service;
        private LoginGate gate;
        private RecoverAccountViewModel viewModel;
        private CancellationTokenSource lifetime;
        private int screenPops;
        private int selfPops;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new FakeAccountService();
            this.gate = new LoginGate();
            this.lifetime = new CancellationTokenSource();
            this.screenPops = 0;
            this.selfPops = 0;
            this.viewModel = new RecoverAccountViewModel(this.service, this.gate);
            this.viewModel.PopScreens = () =>
            {
                ++this.screenPops;
                return UniTask.CompletedTask;
            };
            this.viewModel.PopSelf = () =>
            {
                ++this.selfPops;
                return UniTask.CompletedTask;
            };
        }

        [TearDown]
        public void TearDown()
        {
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        private UniTask StartRecover(string email = Address, string password = Secret)
        {
            this.viewModel.Email = email;
            this.viewModel.Password = password;
            return this.viewModel.Recover.ExecuteAsync(this.lifetime.Token);
        }

        private void AssertGateOpen()
        {
            Assert.That(this.gate.IsCompleted, Is.False, "the gate stays open");
            Assert.That(this.screenPops, Is.Zero, "no screen closes");
        }

        // ---- Success ----

        [Test]
        public void Recover_Success_CompletesTheGateWithEmailAndTheUserId_ThenPopsBothScreensOnce()
        {
            var run = this.StartRecover("  " + Address + " ");
            Assert.That(this.service.RecoverCalls, Is.EqualTo(1));
            Assert.That(this.service.LinkCalls, Is.Zero, "recovery never links");
            Assert.That(this.service.LastEmail, Is.EqualTo(Address), "the email is sent trimmed");
            Assert.That(this.service.LastPassword, Is.EqualTo(Secret));
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.gate.IsCompleted, Is.False);

            this.service.Recover.SetResult("user-recovered");

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            var wait = this.gate.WaitAsync(CancellationToken.None);
            Assert.That(wait.IsCompleted, Is.True, "the gate was completed");
            Assert.That(wait.Result.Method, Is.EqualTo(LoginMethod.Email));
            Assert.That(wait.Result.UserId, Is.EqualTo("user-recovered"));
            Assert.That(this.screenPops, Is.EqualTo(1));
            Assert.That(this.selfPops, Is.Zero);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Password, Is.Empty, "the password is cleared");
            Assert.That(this.viewModel.Recover.CanExecute, Is.False, "the screens are closing");
            Assert.That(this.viewModel.Back.CanExecute, Is.False, "Back cannot pop a third screen");
        }

        [Test]
        public void Recover_EmptyUserId_ShowsAnError_AndLeavesTheGateOpen()
        {
            var run = this.StartRecover();
            this.service.Recover.SetResult(string.Empty);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo(RecoverAccountViewModel.MissingUserId));
            Assert.That(this.viewModel.Busy, Is.False);
            this.AssertGateOpen();
        }

        // ---- Failures ----

        [Test]
        public void Recover_UnknownAccount_ShowsNoAccountFound_AndLeavesTheGateOpen()
        {
            var run = this.StartRecover();
            this.service.Recover.SetException(new AccountException(AccountFailure.UnknownAccount));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo("No account found for that email."));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Recover.CanExecute, Is.True, "the player can try again");
            Assert.That(this.service.LinkCalls, Is.Zero, "an unknown email never creates or links an account");
            this.AssertGateOpen();
        }

        [Test]
        public void Recover_WrongPassword_ShowsItsWording_AndLeavesTheGateOpen()
        {
            var run = this.StartRecover();
            this.service.Recover.SetException(new AccountException(AccountFailure.WrongPassword));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.WrongPassword));
            Assert.That(this.viewModel.Error, Does.Not.Contain(Secret));
            Assert.That(this.viewModel.Busy, Is.False);
            this.AssertGateOpen();
        }

        [Test]
        public void Recover_OtherFailure_UsesAccountMessages_NeverTheExceptionMessage()
        {
            var run = this.StartRecover();
            this.service.Recover.SetException(new InvalidOperationException("raw " + Address));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.Unknown));
            this.AssertGateOpen();
        }

        [Test]
        public void Recover_FailureThenRetry_ClearsTheError_AndCanSucceed()
        {
            var first = this.StartRecover();
            this.service.Recover.SetException(new AccountException(AccountFailure.Network));
            Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo(AccountMessages.Network));

            this.service.Recover = new System.Threading.Tasks.TaskCompletionSource<string>();
            var second = this.viewModel.Recover.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.viewModel.Error, Is.Empty, "a retry clears the error");
            this.service.Recover.SetResult("user-2");

            Assert.That(second.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.gate.IsCompleted, Is.True);
            Assert.That(this.screenPops, Is.EqualTo(1));
        }

        // ---- Validation ----

        [TestCase("", Secret, CredentialRules.InvalidEmail)]
        [TestCase("not-an-email", Secret, CredentialRules.InvalidEmail)]
        [TestCase("a@b.c", Secret, CredentialRules.EmailLength)]
        [TestCase(Address, "", CredentialRules.PasswordTooShort)]
        [TestCase(Address, "short", CredentialRules.PasswordTooShort)]
        public void Recover_InvalidInput_SetsTheError_AndNeverCallsTheService(string email, string password, string expected)
        {
            var run = this.StartRecover(email, password);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo(expected));
            Assert.That(this.service.RecoverCalls, Is.Zero);
            Assert.That(this.viewModel.Busy, Is.False);
            this.AssertGateOpen();
        }

        [Test]
        public void Recover_PasswordLongerThanTheLinkCap_IsStillSent()
        {
            var longSecret = new string('x', CredentialRules.MaxPasswordLength + 1);
            this.StartRecover(Address, longSecret);

            Assert.That(this.service.RecoverCalls, Is.EqualTo(1), "the 128-character cap applies to new links only");
            Assert.That(this.service.LastPassword, Is.EqualTo(longSecret));
        }

        // ---- Cancellation ----

        [Test]
        public void Recover_Cancelled_CompletesNothing_AndSetsNoError()
        {
            var run = this.StartRecover();
            Assert.That(this.viewModel.Busy, Is.True);

            this.lifetime.Cancel();

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
            this.AssertGateOpen();
        }

        [Test]
        public void Recover_ResultAfterCancellation_CompletesNothing()
        {
            this.service.IgnoreCancellation = true;
            var run = this.StartRecover();

            this.lifetime.Cancel();
            this.service.Recover.SetResult("user-late");

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            this.AssertGateOpen();
        }

        // ---- Commands ----

        [Test]
        public void Recover_CannotExecuteWhileBusy()
        {
            this.StartRecover();
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Idle, Is.False);
            Assert.That(this.viewModel.Recover.CanExecute, Is.False);

            this.viewModel.Recover.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.RecoverCalls, Is.EqualTo(1), "no second request starts");
        }

        [Test]
        public void Back_PopsThisScreenOnly_AndCompletesNothing()
        {
            Assert.That(this.viewModel.Back.CanExecute, Is.True);

            this.viewModel.Back.Execute();

            Assert.That(this.selfPops, Is.EqualTo(1));
            Assert.That(this.service.RecoverCalls, Is.Zero);
            this.AssertGateOpen();
        }
    }
}
