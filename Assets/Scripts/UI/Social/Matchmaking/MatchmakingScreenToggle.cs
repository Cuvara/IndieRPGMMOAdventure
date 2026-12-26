namespace Scripts.UI.Social.Matchmaking
{
    using System;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;

    /// <summary>
    /// The production <see cref="IMatchmakingScreenToggle"/> over <see cref="IScreenNavigator"/>:
    /// pops the matchmaking screen when it is the top screen, otherwise pushes
    /// <see cref="MatchmakingViewModel"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>Skips, never queues.</b> A press while the navigator is busy (another push or
    /// pop in flight), or while this toggle's own previous push or pop has not finished, does
    /// nothing. Queuing would replay a stale press after the screen already moved.</para>
    /// <para><b>Never throws into the tick.</b> A cancellation (the scene closing) is ignored.
    /// Any other failure is logged once per instance, as a warning that names only the
    /// exception type; later failures stay silent so a broken layout cannot flood the log.</para>
    /// <para><b>Top only.</b> When another screen covers the matchmaking screen, a press pushes
    /// the matchmaking screen again rather than reaching under the cover.</para>
    /// </remarks>
    public sealed class MatchmakingScreenToggle : IMatchmakingScreenToggle
    {
        private readonly IScreenNavigator navigator;
        private bool running;
        private bool failureLogged;

        public MatchmakingScreenToggle(IScreenNavigator navigator)
        {
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.Log = message => UnityEngine.Debug.LogWarning(message);
        }

        /// <summary>Writes the one failure warning. Internal so EditMode tests count it.</summary>
        internal Action<string> Log { get; set; }

        /// <inheritdoc />
        public void Toggle()
        {
            if (this.running || this.navigator.IsBusy) return;
            this.ToggleAsync().Forget();
        }

        /// <summary>
        /// The body of <see cref="Toggle"/>. Completes without throwing; internal so EditMode
        /// tests await it.
        /// </summary>
        internal async UniTask ToggleAsync()
        {
            if (this.running || this.navigator.IsBusy) return;

            this.running = true;
            var closing = this.navigator.Top is MatchmakingViewModel;
            try
            {
                if (closing)
                {
                    await this.navigator.PopAsync();
                }
                else
                {
                    await this.navigator.PushAsync<MatchmakingViewModel>();
                }
            }
            catch (OperationCanceledException)
            {
                // The scene is closing.
            }
            catch (Exception exception)
            {
                if (!this.failureLogged)
                {
                    this.failureLogged = true;
                    this.Log?.Invoke(
                        $"[Matchmaking] matchmaking screen did not {(closing ? "close" : "open")} ({exception.GetType().Name}).");
                }
            }
            finally
            {
                this.running = false;
            }
        }
    }
}
