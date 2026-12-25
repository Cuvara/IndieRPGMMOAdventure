namespace Scripts.UI.Characters
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Hands the character picker's choice to whoever waits for it (the session flow waits here
    /// after authentication and before the gateway token). The screen completes it once; every
    /// waiter sees that result. Same semantics as <see cref="Scripts.UI.Login.LoginGate"/>.
    /// </summary>
    /// <remarks>
    /// <para>Continuations run asynchronously, so completing the gate from a click never runs
    /// the session flow inline inside the screen's command.</para>
    /// <para>A cancelled <see cref="WaitAsync"/> token ends that wait only: the gate stays
    /// open and a later wait still receives the screen's result.</para>
    /// <para><see cref="Reset"/> starts a fresh wait after a completed one, for returning to the
    /// picker (for example after signing out). Resetting an open gate changes nothing,
    /// so a pending waiter is never orphaned.</para>
    /// </remarks>
    public sealed class CharacterPickerGate
    {
        private readonly object sync = new object();
        private TaskCompletionSource<CharacterPickResult> completion = NewCompletion();

        /// <summary>True once the screen has completed the current wait.</summary>
        public bool IsCompleted
        {
            get
            {
                lock (this.sync) return this.completion.Task.IsCompleted;
            }
        }

        /// <summary>Waits for the screen's choice.</summary>
        /// <param name="cancellationToken">Cancels this wait only, never the gate.</param>
        public Task<CharacterPickResult> WaitAsync(CancellationToken cancellationToken)
        {
            Task<CharacterPickResult> task;
            lock (this.sync) task = this.completion.Task;

            if (task.IsCompleted || !cancellationToken.CanBeCanceled) return task;
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<CharacterPickResult>(cancellationToken);

            return WaitCoreAsync(task, cancellationToken);
        }

        /// <summary>Completes the current wait with <paramref name="result"/>.</summary>
        /// <returns>False when the wait was already completed; the first result stands.</returns>
        public bool TryComplete(CharacterPickResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            TaskCompletionSource<CharacterPickResult> current;
            lock (this.sync) current = this.completion;
            return current.TrySetResult(result);
        }

        /// <summary>Starts a fresh wait when the current one is completed; no effect on an open gate.</summary>
        public void Reset()
        {
            lock (this.sync)
            {
                if (this.completion.Task.IsCompleted) this.completion = NewCompletion();
            }
        }

        private static TaskCompletionSource<CharacterPickResult> NewCompletion()
        {
            return new TaskCompletionSource<CharacterPickResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task<CharacterPickResult> WaitCoreAsync(Task<CharacterPickResult> task, CancellationToken cancellationToken)
        {
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, cancelled.Task) != task)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            return await task;
        }
    }
}
