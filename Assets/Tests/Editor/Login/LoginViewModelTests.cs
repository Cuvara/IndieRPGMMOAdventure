namespace Tests.Editor.Login
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Login;

    /// <summary>
    /// <see cref="LoginViewModel"/> against a fake <see cref="ILoginService"/> whose requests
    /// stay pending until the test settles them, and the <see cref="LoginGate"/> it completes.
    /// </summary>
    /// <remarks>
    /// The commands run through <c>AsyncUICommand.ExecuteAsync</c> with a test-owned token that
    /// stands for the screen's lifetime, and <see cref="LoginViewModel.PopScreen"/> is replaced,
    /// so no navigator is needed. The synchronization context is cleared so the fake's
    /// completions resume the ViewModel inline, on the test thread.
    /// </remarks>
    public sealed class LoginViewModelTests
    {
        private SynchronizationContext saved;
        private FakeLoginService service;
        private LoginGate gate;
        private LoginViewModel viewModel;
        private CancellationTokenSource lifetime;
        private int pops;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new FakeLoginService();
            this.gate = new LoginGate();
            this.lifetime = new CancellationTokenSource();
            this.pops = 0;
            this.viewModel = this.NewViewModel(null);
        }

        [TearDown]
        public void TearDown()
        {
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        private LoginViewModel NewViewModel(Func<Exception, string> describe)
        {
            var created = new LoginViewModel(this.service, this.gate, describe);
            created.PopScreen = () =>
            {
                ++this.pops;
                return UniTask.CompletedTask;
            };
            return created;
        }

        private static LoginResult ResultOf(LoginGate gate)
        {
            var wait = gate.WaitAsync(CancellationToken.None);
            Assert.That(wait.IsCompleted, Is.True, "the gate was completed");
            return wait.Result;
        }

        // ---- Guest ----

        [Test]
        public void Guest_Success_CompletesTheGateWithGuestAndTheUserId_ThenPops()
        {
            var run = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.GuestCalls, Is.EqualTo(1));
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.gate.IsCompleted, Is.False);

            this.service.Guest.SetResult("user-guest");

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            var result = ResultOf(this.gate);
            Assert.That(result.Method, Is.EqualTo(LoginMethod.Guest));
            Assert.That(result.UserId, Is.EqualTo("user-guest"));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.service.EmailCalls, Is.Zero);
        }

        [Test]
        public void Busy_DisablesEveryCommand_AndASecondClickSendsNothing()
        {
            Assert.That(this.viewModel.PlayAsGuest.CanExecute, Is.True);
            Assert.That(this.viewModel.SignInWithEmail.CanExecute, Is.True);
            Assert.That(this.viewModel.Idle, Is.True);

            _ = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Idle, Is.False);
            Assert.That(this.viewModel.PlayAsGuest.CanExecute, Is.False);
            Assert.That(this.viewModel.SignInWithEmail.CanExecute, Is.False);

            this.viewModel.Email = "a@b.c";
            this.viewModel.Password = "secret";
            _ = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);
            _ = this.viewModel.SignInWithEmail.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.GuestCalls, Is.EqualTo(1));
            Assert.That(this.service.EmailCalls, Is.Zero);
        }

        // ---- Email ----

        [Test]
        public void Email_Success_CompletesTheGateWithEmail_AndSendsTheTrimmedAddress()
        {
            this.viewModel.Email = "  player@example.com ";
            this.viewModel.Password = " pass word ";

            _ = this.viewModel.SignInWithEmail.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.EmailCalls, Is.EqualTo(1));
            Assert.That(this.service.LastEmail, Is.EqualTo("player@example.com"));
            Assert.That(this.service.LastPassword, Is.EqualTo(" pass word "), "the password is sent as typed");

            this.service.Email.SetResult("user-email");

            var result = ResultOf(this.gate);
            Assert.That(result.Method, Is.EqualTo(LoginMethod.Email));
            Assert.That(result.UserId, Is.EqualTo("user-email"));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.service.GuestCalls, Is.Zero);
        }

        [Test]
        public void Email_Failure_SetsTheError_LeavesTheGateOpen_AndClearsBusy()
        {
            this.viewModel.Email = "player@example.com";
            this.viewModel.Password = "wrong";

            var run = this.viewModel.SignInWithEmail.ExecuteAsync(this.lifetime.Token);
            this.service.Email.SetException(new InvalidOperationException("Invalid credentials."));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded), "the failure is handled, not rethrown");
            Assert.That(this.viewModel.Error, Is.EqualTo("Invalid credentials."));
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.SignInWithEmail.CanExecute, Is.True, "the player can try again");
            Assert.That(this.viewModel.PlayAsGuest.CanExecute, Is.True);
            Assert.That(this.pops, Is.Zero);
        }

        [Test]
        public void Failure_UsesTheInjectedWording_AndARetryClearsTheError()
        {
            this.viewModel = this.NewViewModel(exception => "Could not sign in: " + exception.GetType().Name);

            _ = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);
            this.service.Guest.SetException(new TimeoutException("raw"));
            Assert.That(this.viewModel.Error, Is.EqualTo("Could not sign in: TimeoutException"));

            this.service.Guest = new TaskCompletionSource<string>();
            _ = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.viewModel.Error, Is.Empty, "a new attempt clears the previous error");
            this.service.Guest.SetResult("user-guest");
            Assert.That(ResultOf(this.gate).UserId, Is.EqualTo("user-guest"));
        }

        [TestCase("", "")]
        [TestCase("player@example.com", "")]
        [TestCase("", "secret")]
        [TestCase("   ", "secret")]
        public void Email_EmptyField_SetsTheErrorLocally_AndNeverCallsTheService(string email, string password)
        {
            this.viewModel.Email = email;
            this.viewModel.Password = password;

            var run = this.viewModel.SignInWithEmail.ExecuteAsync(this.lifetime.Token);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.service.EmailCalls, Is.Zero);
            Assert.That(this.viewModel.Error, Is.EqualTo(LoginViewModel.MissingCredentials));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.gate.IsCompleted, Is.False);
        }

        // ---- Cancellation ----

        [Test]
        public void Cancel_MidRequest_LeavesTheErrorEmpty_AndTheGateOpen()
        {
            this.viewModel.Email = "player@example.com";
            this.viewModel.Password = "secret";
            var run = this.viewModel.SignInWithEmail.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.viewModel.Busy, Is.True);

            this.lifetime.Cancel();

            Assert.That(this.service.Email.Task.IsCanceled, Is.True, "the fake saw the screen's token");
            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.pops, Is.Zero);
        }

        [Test]
        public void Cancel_ThenALateSuccess_StillCompletesNothing()
        {
            this.service.IgnoreCancellation = true;
            _ = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);

            this.lifetime.Cancel();
            this.service.Guest.SetResult("user-late");

            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.pops, Is.Zero);
        }

        // ---- Recover ----

        [Test]
        public void Recover_ExecutesWhileIdle_OpensTheRecoverScreen()
        {
            var opens = 0;
            this.viewModel.OpenRecover = () =>
            {
                ++opens;
                return UniTask.CompletedTask;
            };

            Assert.That(this.viewModel.Recover.CanExecute, Is.True);

            this.viewModel.Recover.Execute();

            Assert.That(opens, Is.EqualTo(1));
            Assert.That(this.service.GuestCalls + this.service.EmailCalls, Is.Zero, "opening the screen authenticates nothing");
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.pops, Is.Zero);
        }

        [Test]
        public void Recover_CannotExecuteWhileBusy_AndReturnsWhenIdle()
        {
            var opens = 0;
            this.viewModel.OpenRecover = () =>
            {
                ++opens;
                return UniTask.CompletedTask;
            };

            var run = this.viewModel.PlayAsGuest.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Recover.CanExecute, Is.False);

            this.viewModel.Recover.Execute();
            Assert.That(opens, Is.Zero);

            this.service.Guest.SetException(new InvalidOperationException("boom"));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Recover.CanExecute, Is.True);
        }

        // ---- LoginGate ----

        [Test]
        public void Gate_FirstResultStands()
        {
            Assert.That(this.gate.TryComplete(new LoginResult(LoginMethod.Guest, "first")), Is.True);
            Assert.That(this.gate.TryComplete(new LoginResult(LoginMethod.Email, "second")), Is.False);
            Assert.That(ResultOf(this.gate).UserId, Is.EqualTo("first"));
        }

        [Test]
        public void Gate_CancelledWait_EndsThatWaitOnly()
        {
            using (var waiter = new CancellationTokenSource())
            {
                var cancelled = this.gate.WaitAsync(waiter.Token);
                var other = this.gate.WaitAsync(CancellationToken.None);
                waiter.Cancel();

                Assert.That(() => cancelled.Wait(TimeSpan.FromSeconds(5)), Throws.InstanceOf<AggregateException>());
                Assert.That(cancelled.IsCanceled, Is.True);
                Assert.That(this.gate.IsCompleted, Is.False, "the gate stays open");

                this.gate.TryComplete(new LoginResult(LoginMethod.Guest, "user"));
                Assert.That(other.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(other.Result.UserId, Is.EqualTo("user"));
            }
        }

        [Test]
        public void Gate_CancellableWait_ReceivesTheResult()
        {
            using (var waiter = new CancellationTokenSource())
            {
                var wait = this.gate.WaitAsync(waiter.Token);
                this.gate.TryComplete(new LoginResult(LoginMethod.Email, "user"));

                Assert.That(wait.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(wait.Result.Method, Is.EqualTo(LoginMethod.Email));
            }
        }

        [Test]
        public void Gate_Reset_StartsAFreshWaitOnlyAfterCompletion()
        {
            var pending = this.gate.WaitAsync(CancellationToken.None);
            this.gate.Reset();
            Assert.That(this.gate.TryComplete(new LoginResult(LoginMethod.Guest, "one")), Is.True);
            Assert.That(pending.Result.UserId, Is.EqualTo("one"), "resetting an open gate orphaned nobody");

            this.gate.Reset();
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.gate.WaitAsync(CancellationToken.None).IsCompleted, Is.False);
            Assert.That(this.gate.TryComplete(new LoginResult(LoginMethod.Email, "two")), Is.True);
            Assert.That(ResultOf(this.gate).UserId, Is.EqualTo("two"));
        }

        private sealed class FakeLoginService : ILoginService
        {
            // No RunContinuationsAsynchronously: settling a request resumes the ViewModel inline.
            public TaskCompletionSource<string> Guest = new TaskCompletionSource<string>();
            public TaskCompletionSource<string> Email = new TaskCompletionSource<string>();
            public bool IgnoreCancellation;
            public int GuestCalls;
            public int EmailCalls;
            public string LastEmail;
            public string LastPassword;

            public Task<string> AuthenticateGuestAsync(CancellationToken cancellationToken)
            {
                ++this.GuestCalls;
                return this.Track(this.Guest, cancellationToken);
            }

            public Task<string> AuthenticateEmailAsync(string email, string password, CancellationToken cancellationToken)
            {
                ++this.EmailCalls;
                this.LastEmail = email;
                this.LastPassword = password;
                return this.Track(this.Email, cancellationToken);
            }

            private Task<string> Track(TaskCompletionSource<string> source, CancellationToken cancellationToken)
            {
                if (!this.IgnoreCancellation) cancellationToken.Register(() => source.TrySetCanceled(cancellationToken));
                return source.Task;
            }
        }
    }
}
