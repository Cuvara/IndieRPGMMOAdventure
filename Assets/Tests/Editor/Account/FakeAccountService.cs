namespace Tests.Editor.Account
{
    using System.Threading;
    using System.Threading.Tasks;
    using Scripts.UI.Account;

    /// <summary>
    /// An <see cref="IAccountService"/> whose requests stay pending until the test settles them
    /// through the public <see cref="TaskCompletionSource{TResult}"/> fields.
    /// </summary>
    /// <remarks>
    /// No <c>RunContinuationsAsynchronously</c>: settling a request resumes the ViewModel inline,
    /// on the test thread. A cancelled token cancels the pending request unless
    /// <see cref="IgnoreCancellation"/> is set.
    /// </remarks>
    public sealed class FakeAccountService : IAccountService
    {
        public TaskCompletionSource<string> RecoveryEmail = new TaskCompletionSource<string>();
        public TaskCompletionSource<bool> Link = new TaskCompletionSource<bool>();
        public TaskCompletionSource<string> Recover = new TaskCompletionSource<string>();
        public bool Session = true;
        public bool IgnoreCancellation;
        public int RecoveryEmailCalls;
        public int LinkCalls;
        public int RecoverCalls;
        public string LastEmail;
        public string LastPassword;

        public bool HasSession => this.Session;

        public Task<string> GetRecoveryEmailAsync(CancellationToken cancellationToken)
        {
            ++this.RecoveryEmailCalls;
            return this.Track(this.RecoveryEmail, cancellationToken);
        }

        public Task LinkEmailAsync(string email, string password, CancellationToken cancellationToken)
        {
            ++this.LinkCalls;
            this.LastEmail = email;
            this.LastPassword = password;
            return this.Track(this.Link, cancellationToken);
        }

        public Task<string> RecoverWithEmailAsync(string email, string password, CancellationToken cancellationToken)
        {
            ++this.RecoverCalls;
            this.LastEmail = email;
            this.LastPassword = password;
            return this.Track(this.Recover, cancellationToken);
        }

        private Task<T> Track<T>(TaskCompletionSource<T> source, CancellationToken cancellationToken)
        {
            if (!this.IgnoreCancellation) cancellationToken.Register(() => source.TrySetCanceled(cancellationToken));
            return source.Task;
        }
    }
}
