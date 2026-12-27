namespace Scripts.DI.Matchmaking
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Social;
    using Cysharp.Threading.Tasks;
    using Scripts.Nakama.Social;
    using Scripts.UI.Social.Matchmaking;

    /// <summary>
    /// The matchmaking screen's <see cref="IMatchmakingClient"/> over the scene's social
    /// connection (<see cref="ISocialMatchSource"/>, in production <see cref="SocialService"/>) and
    /// its <see cref="IMatchmakingService"/>. The UI assembly cannot see the Nakama assembly, so the
    /// DI layer joins the two here.
    /// </summary>
    /// <remarks>
    /// <para><b>Lifecycle, like <see cref="MatchEnterWorldBridge"/>.</b> The adapter attaches to the
    /// service's <c>StateChanged</c>, <c>MatchFound</c>, <c>TicketTimedOut</c> and
    /// <c>MatchCancelled</c> when the source raises <c>Connected</c> (or is connected already), and
    /// detaches when it raises <c>Closed</c> and on <see cref="Dispose"/>. Both transitions raise
    /// <see cref="Changed"/>. While detached, <see cref="IsAvailable"/> is false and both calls throw
    /// <see cref="MatchmakingClientException"/> with <see cref="MatchmakingFailure.Unavailable"/>.</para>
    /// <para><b>It never enters the world.</b> <see cref="MatchEnterWorldBridge"/> routes a found
    /// match into the enter-world path; this adapter only mirrors the state for the screen.
    /// <see cref="LastMatch"/> is the last <c>MatchFound</c>; it is cleared when the state is Idle again
    /// (cancel, timeout, server cancel) and when the connection closes.</para>
    /// <para><b>Notices.</b> <see cref="Notice"/> is raised for <c>TicketTimedOut</c>
    /// (<see cref="MatchmakingNoticeKind.TimedOut"/>) and <c>MatchCancelled</c>
    /// (<see cref="MatchmakingNoticeKind.CancelledByServer"/>) only. The player's own cancel does not
    /// raise it: the service raises no <c>MatchCancelled</c> for it, and a <c>MatchCancelled</c> that
    /// arrives while this adapter's own <see cref="CancelAsync"/> call is in flight is dropped as well.</para>
    /// <para><b>Failure mapping (<see cref="ToFailure"/>).</b> A <see cref="SocialException"/> becomes
    /// a result for Refused, InvalidArgument, Muted, Banned and NotFound, with
    /// <see cref="MatchmakingFailure.Refused"/>; other failures become
    /// <see cref="MatchmakingClientException"/>. NotConnected is
    /// <see cref="MatchmakingFailure.Unavailable"/>; RateLimited, Timeout and Unknown are
    /// <see cref="MatchmakingFailure.Network"/>. The message names the call and the code, never the
    /// server's text. An <see cref="OperationCanceledException"/> passes through unchanged, and any
    /// other exception passes through too (the screen shows it as
    /// <see cref="MatchmakingFailure.Network"/>).</para>
    /// <para>See docs/UI-ARCHITECTURE.md "Matchmaking screen".</para>
    /// </remarks>
    public sealed class NakamaMatchmakingClient : IMatchmakingClient, IDisposable
    {
        private readonly ISocialMatchSource source;
        private IMatchmakingService service;
        private MatchFound lastMatch;
        private int cancelsInFlight;
        private bool disposed;

        /// <param name="source">The social connection whose matchmaking service the screen drives.</param>
        public NakamaMatchmakingClient(ISocialMatchSource source)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.source.Connected += this.Attach;
            this.source.Closed += this.Detach;
            if (this.source.IsConnected)
            {
                this.Attach();
            }
        }

        /// <inheritdoc />
        public bool IsAvailable => this.service != null;

        /// <inheritdoc />
        public MatchmakingState State => this.service != null ? this.service.State : MatchmakingState.Idle;

        /// <inheritdoc />
        public MatchmakingTicket CurrentTicket => this.service?.CurrentTicket;

        /// <inheritdoc />
        public MatchFound LastMatch => this.lastMatch;

        /// <inheritdoc />
        public event Action Changed;

        /// <inheritdoc />
        public event Action<MatchmakingNotice> Notice;

        /// <inheritdoc />
        public async UniTask<MatchmakingCallResult> QueueAsync(string contentId, CancellationToken cancellationToken)
        {
            var current = this.RequireService("queue");
            try
            {
                return MatchmakingCallResult.Success(await current.QueueAsync(contentId, cancellationToken));
            }
            catch (SocialException failure) when (ToFailure(failure.Code) == MatchmakingFailure.Refused)
            {
                return MatchmakingCallResult.Refused;
            }
            catch (SocialException failure)
            {
                throw Map(failure, "queue");
            }
        }

        /// <inheritdoc />
        public async UniTask<MatchmakingCallResult> CancelAsync(CancellationToken cancellationToken)
        {
            var current = this.RequireService("cancel");
            this.cancelsInFlight++;
            try
            {
                await current.CancelAsync(cancellationToken);
            }
            catch (SocialException failure) when (ToFailure(failure.Code) == MatchmakingFailure.Refused)
            {
                return MatchmakingCallResult.Refused;
            }
            catch (SocialException failure)
            {
                throw Map(failure, "cancel");
            }
            finally
            {
                this.cancelsInFlight--;
            }

            // The service goes Idle itself; this only makes sure a match the screen still showed goes too.
            if (this.disposed || !ReferenceEquals(current, this.service)) return MatchmakingCallResult.Success();
            if (this.ClearLastMatchWhenIdle())
            {
                this.Changed?.Invoke();
            }

            return MatchmakingCallResult.Success();
        }

        /// <summary>Detaches from the service and the source. The adapter stays unavailable afterwards.</summary>
        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.source.Connected -= this.Attach;
            this.source.Closed -= this.Detach;
            this.Unhook();
        }

        /// <summary>
        /// Classifies a social error code as the screen's failure kind. Public and static so it can
        /// be tested without a connection.
        /// </summary>
        public static MatchmakingFailure ToFailure(SocialErrorCode code)
        {
            switch (code)
            {
                case SocialErrorCode.Refused:
                case SocialErrorCode.InvalidArgument:
                case SocialErrorCode.Muted:
                case SocialErrorCode.Banned:
                case SocialErrorCode.NotFound:
                    return MatchmakingFailure.Refused;
                case SocialErrorCode.NotConnected:
                    return MatchmakingFailure.Unavailable;
                default:
                    return MatchmakingFailure.Network;
            }
        }

        /// <summary>Wraps a failed call; the original exception is the inner exception.</summary>
        public static MatchmakingClientException Map(SocialException failure, string call)
        {
            if (failure == null) throw new ArgumentNullException(nameof(failure));
            return new MatchmakingClientException(
                ToFailure(failure.Code),
                $"Matchmaking {call} failed: {failure.Code}.",
                failure);
        }

        private IMatchmakingService RequireService(string call)
        {
            if (this.disposed || this.service == null)
            {
                throw new MatchmakingClientException(
                    MatchmakingFailure.Unavailable,
                    $"Matchmaking {call} failed: the social connection is not open.");
            }

            return this.service;
        }

        private void Attach()
        {
            if (this.disposed) return;

            // A reconnect hands out a new service; leave the old one first.
            this.Unhook();
            this.service = this.source.Matchmaking;
            this.service.StateChanged += this.OnStateChanged;
            this.service.MatchFound += this.OnMatchFound;
            this.service.TicketTimedOut += this.OnTicketTimedOut;
            this.service.MatchCancelled += this.OnMatchCancelled;
            this.ClearLastMatchWhenIdle();
            this.Changed?.Invoke();
        }

        private void Detach()
        {
            if (this.service == null) return;

            this.Unhook();
            this.lastMatch = null;
            this.Changed?.Invoke();
        }

        private void Unhook()
        {
            var current = this.service;
            if (current == null) return;

            current.StateChanged -= this.OnStateChanged;
            current.MatchFound -= this.OnMatchFound;
            current.TicketTimedOut -= this.OnTicketTimedOut;
            current.MatchCancelled -= this.OnMatchCancelled;
            this.service = null;
        }

        private void OnStateChanged(MatchmakingState state)
        {
            this.ClearLastMatchWhenIdle();
            this.Changed?.Invoke();
        }

        private void OnMatchFound(MatchFound match)
        {
            this.lastMatch = match;
            this.Changed?.Invoke();
        }

        private void OnTicketTimedOut(MatchmakerTimeout timeout)
        {
            this.Notice?.Invoke(new MatchmakingNotice(MatchmakingNoticeKind.TimedOut, timeout?.Reason));
        }

        private void OnMatchCancelled(MatchCancelled cancelled)
        {
            // The player's own cancel is never a server notice.
            if (this.cancelsInFlight > 0) return;

            this.Notice?.Invoke(new MatchmakingNotice(MatchmakingNoticeKind.CancelledByServer, cancelled?.Reason));
        }

        /// <summary>Clears <see cref="LastMatch"/> when the service is Idle; true when something was cleared.</summary>
        private bool ClearLastMatchWhenIdle()
        {
            if (this.lastMatch == null || this.State != MatchmakingState.Idle) return false;

            this.lastMatch = null;
            return true;
        }
    }
}
