namespace Scripts.UI.Social.Report
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The report-player screen's ViewModel (MVVM on com.cuvara.uitoolkit): the reported player,
    /// a reason picked from the fixed <see cref="ReportReasons"/> list, an optional note, and the
    /// submit / cancel intents. The model is the <see cref="ReportPlayerRequest"/> the caller
    /// pushes the screen with (target and chat message; no reason yet).
    /// </summary>
    /// <remarks>
    /// <para><b>One call, only when the input is valid.</b> <see cref="Submit"/> calls
    /// <see cref="IReportPlayerClient.ReportAsync"/> once with the target, the chosen reason id,
    /// the trimmed note and the channel and message ids. It is disabled, and does nothing when
    /// executed anyway, while <see cref="Validate"/> finds a problem: no reason chosen, a field over
    /// the server's byte bound, or the target is the player. A call in flight, or a report already
    /// accepted, also disables it, so one screen never files the same report twice.</para>
    /// <para><b>Bounds mirror the server.</b> The <c>report_player</c> RPC accepts a reason up to
    /// <see cref="MaxReasonBytes"/>, a note up to <see cref="MaxNoteBytes"/>, a target id up to
    /// <see cref="MaxTargetBytes"/>, and channel and message ids up to <see cref="MaxIdBytes"/>
    /// (UTF-8 bytes). The screen checks the same limits so a refusal for size does not cost a
    /// round trip. The server stays the authority: it checks again.</para>
    /// <para><b>Results.</b> Success shows <see cref="SuccessText"/> and keeps the server's report id
    /// in <see cref="ReportId"/>. A failure shows one fixed line per <see cref="ReportPlayerFailure"/>
    /// (<see cref="DescribeError"/>); the diagnostic (<see cref="Exception.Message"/>) goes to
    /// <see cref="Log"/>, never to the screen. After a failure the form stays so the player can retry.</para>
    /// <para><b>Lifetime.</b> <see cref="OnInitializeAsync"/> resets the form and starts a session
    /// token linked to the screen's lifetime. Closing the screen cancels a pending call and drops
    /// its answer; a command after that calls nothing. <see cref="PopScreen"/> defaults to the
    /// navigator's <c>PopAsync</c>; both it and <see cref="OpenAsync"/> are internal so EditMode
    /// tests run without a navigator.</para>
    /// </remarks>
    public sealed class ReportPlayerViewModel : BaseScreenViewModel<ReportPlayerRequest>
    {
        /// <summary>The server's longest reason, in UTF-8 bytes.</summary>
        public const int MaxReasonBytes = 64;

        /// <summary>The server's longest note, in UTF-8 bytes.</summary>
        public const int MaxNoteBytes = 500;

        /// <summary>The server's longest target user id, in UTF-8 bytes.</summary>
        public const int MaxTargetBytes = 128;

        /// <summary>The server's longest channel id and message id, in UTF-8 bytes.</summary>
        public const int MaxIdBytes = 128;

        /// <summary>Shown after the server accepted the report.</summary>
        public const string SuccessText = "Report sent. Thank you.";

        /// <summary>The validation line while no reason is chosen.</summary>
        public const string NoReasonText = "Choose a reason.";

        /// <summary>The validation line when the reason is over <see cref="MaxReasonBytes"/> (not reachable from the fixed reason list).</summary>
        public const string ReasonTooLongText = "The reason is too long.";

        /// <summary>The validation line when the note is over <see cref="MaxNoteBytes"/>.</summary>
        public const string NoteTooLongText = "The note is too long.";

        /// <summary>The validation line when an id is over the server's bound.</summary>
        public const string IdTooLongText = "This report cannot be sent: an id is too long.";

        /// <summary>The validation line when the target is the player.</summary>
        public const string SelfReportText = "You cannot report yourself.";

        /// <summary>The error line for <see cref="ReportPlayerFailure.InvalidArgument"/>.</summary>
        public const string InvalidArgumentText = "The server did not accept the report. Check the reason and the note.";

        /// <summary>The error line for <see cref="ReportPlayerFailure.RateLimited"/>.</summary>
        public const string RateLimitedText = "You are sending reports too fast. Wait a minute and try again.";

        /// <summary>The error line for <see cref="ReportPlayerFailure.Unauthenticated"/>.</summary>
        public const string UnauthenticatedText = "You are signed out. Sign in again to send a report.";

        /// <summary>The error line for a call that never got the server's answer, or any other failure.</summary>
        public const string UnavailableText = "The report service is unreachable. Try again.";

        private readonly IReportPlayerClient client;
        private CancellationTokenSource session;
        private ReportPlayerRequest target;
        private string selectedReason = ReportReasons.PlaceholderLabel;
        private string note = string.Empty;
        private string error = string.Empty;
        private string reportId = string.Empty;
        private bool succeeded;
        private int pending;
        private bool open;

        /// <param name="client">The report call and the signed-in player's id.</param>
        public ReportPlayerViewModel(IReportPlayerClient client)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.PopScreen = () => this.Nav.PopAsync();
            this.Log = message => UnityEngine.Debug.LogWarning(message);

            this.Submit = this.AsyncCommand(this.SubmitAsync, this.CanSubmit);
            this.Cancel = new UICommand(() => this.PopScreen().Forget());
        }

        /// <summary>The display text of each dropdown choice: the placeholder first, then the reasons.</summary>
        public IReadOnlyList<string> ReasonChoices => ReportReasons.ChoiceLabels;

        /// <summary>The name the screen shows for the reported player: the display name, or the user id when there is none.</summary>
        [CreateProperty]
        public string TargetLabel
        {
            get
            {
                if (this.target == null) return string.Empty;
                return this.target.TargetDisplayName.Trim().Length > 0 ? this.target.TargetDisplayName.Trim() : this.target.TargetUserId;
            }
        }

        /// <summary>True when the report is about one chat message.</summary>
        [CreateProperty]
        public bool HasMessage => this.target != null && this.target.MessageId.Length > 0;

        /// <summary>The label of the chosen reason, or <see cref="ReportReasons.PlaceholderLabel"/>. The dropdown binds to it.</summary>
        [CreateProperty]
        public string SelectedReason
        {
            get => this.selectedReason;
            set
            {
                var label = value ?? ReportReasons.PlaceholderLabel;
                if (!this.Set(ref this.selectedReason, label)) return;
                this.InputChanged();
            }
        }

        /// <summary>The player's free text. Optional; sent trimmed.</summary>
        [CreateProperty]
        public string Note
        {
            get => this.note;
            set
            {
                if (!this.Set(ref this.note, value ?? string.Empty)) return;
                this.NotifyAlso(nameof(this.NoteCounter));
                this.InputChanged();
            }
        }

        /// <summary>"used/500" bytes of the trimmed note; the same limit the server enforces.</summary>
        [CreateProperty]
        public string NoteCounter => Utf8Bytes(this.note.Trim()) + "/" + MaxNoteBytes;

        /// <summary>Why <see cref="Submit"/> is disabled (no reason, note too long, self-report), or empty when the input is valid.</summary>
        [CreateProperty]
        public string ValidationError => this.CurrentValidation();

        /// <summary>True while <see cref="ValidationError"/> has text.</summary>
        [CreateProperty]
        public bool HasValidationError => this.CurrentValidation().Length > 0;

        /// <summary>The last failed call as one player-facing line, or empty.</summary>
        [CreateProperty]
        public string Error
        {
            get => this.error;
            private set
            {
                if (this.Set(ref this.error, value ?? string.Empty)) this.NotifyAlso(nameof(this.HasError));
            }
        }

        /// <summary>True while <see cref="Error"/> has text.</summary>
        [CreateProperty]
        public bool HasError => this.error.Length > 0;

        /// <summary>True while the report call is in flight.</summary>
        [CreateProperty]
        public bool Busy => this.pending > 0;

        /// <summary>True once the server accepted the report. The form gives way to <see cref="SuccessText"/>.</summary>
        [CreateProperty]
        public bool Succeeded
        {
            get => this.succeeded;
            private set
            {
                if (this.Set(ref this.succeeded, value)) this.NotifyAlso(nameof(this.ShowForm));
            }
        }

        /// <summary>True while the form (reason, note, Submit) is shown: until the report is accepted.</summary>
        [CreateProperty]
        public bool ShowForm => !this.succeeded;

        /// <summary>The server's report id for the accepted report, or empty.</summary>
        [CreateProperty]
        public string ReportId => this.reportId;

        /// <summary>The line the screen shows after success.</summary>
        [CreateProperty]
        public string ResultText => this.succeeded ? SuccessText : string.Empty;

        /// <summary>Files the report. Enabled while the input is valid and no call is in flight or accepted.</summary>
        public AsyncUICommand Submit { get; }

        /// <summary>Closes the screen without sending (or after the report was sent).</summary>
        public UICommand Cancel { get; }

        /// <summary>Closes the screen. Defaults to the navigator's <c>PopAsync</c>; internal so EditMode tests replace it.</summary>
        internal Func<UniTask> PopScreen { get; set; }

        /// <summary>Writes a failed call's diagnostic. Defaults to a warning; internal so EditMode tests read it.</summary>
        internal Action<string> Log { get; set; }

        /// <summary>
        /// The reason to show the player for why <paramref name="request"/> cannot be sent, or empty
        /// when it can. Checks the server's bounds (UTF-8 bytes): reason non-blank and at most
        /// <see cref="MaxReasonBytes"/>, note at most <see cref="MaxNoteBytes"/>, target id at most
        /// <see cref="MaxTargetBytes"/>, channel and message ids at most <see cref="MaxIdBytes"/>;
        /// and that the target is not <paramref name="ownUserId"/>.
        /// </summary>
        public static string Validate(ReportPlayerRequest request, string ownUserId)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            if (string.IsNullOrWhiteSpace(request.Reason)) return NoReasonText;
            if (Utf8Bytes(request.Reason) > MaxReasonBytes) return ReasonTooLongText;
            if (Utf8Bytes(request.Note) > MaxNoteBytes) return NoteTooLongText;
            if (Utf8Bytes(request.TargetUserId) > MaxTargetBytes
                || Utf8Bytes(request.ChannelId) > MaxIdBytes
                || Utf8Bytes(request.MessageId) > MaxIdBytes)
            {
                return IdTooLongText;
            }

            if (!string.IsNullOrEmpty(ownUserId) && string.Equals(request.TargetUserId, ownUserId, StringComparison.Ordinal))
            {
                return SelfReportText;
            }

            return string.Empty;
        }

        /// <summary>
        /// The player-facing line for a failed call: one fixed line per
        /// <see cref="ReportPlayerFailure"/>; any other exception, <see cref="UnavailableText"/>.
        /// The diagnostic <see cref="Exception.Message"/> is never shown. Null gives empty.
        /// </summary>
        public static string DescribeError(Exception exception)
        {
            if (exception == null) return string.Empty;
            if (!(exception is ReportPlayerException failure)) return UnavailableText;

            switch (failure.Failure)
            {
                case ReportPlayerFailure.InvalidArgument: return InvalidArgumentText;
                case ReportPlayerFailure.RateLimited: return RateLimitedText;
                case ReportPlayerFailure.Unauthenticated: return UnauthenticatedText;
                default: return UnavailableText;
            }
        }

        protected override UniTask OnInitializeAsync(ReportPlayerRequest model, ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            return this.OpenAsync(model, subscriptions, cancellationToken);
        }

        /// <summary>
        /// The body of <see cref="OnInitializeAsync"/>: reset the form for <paramref name="model"/>
        /// and start the session. Disposing <paramref name="subscriptions"/> or cancelling
        /// <paramref name="cancellationToken"/> ends it. Internal so EditMode tests drive it
        /// without a navigator.
        /// </summary>
        internal UniTask OpenAsync(ReportPlayerRequest model, ScreenSubscriptions subscriptions, CancellationToken cancellationToken)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (subscriptions == null) throw new ArgumentNullException(nameof(subscriptions));

            // A retained screen binds again: end the previous session first.
            this.EndSession();

            var current = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.session = current;
            this.open = true;
            this.target = model;

            subscriptions.AddAction(() =>
            {
                if (ReferenceEquals(this.session, current)) this.EndSession();
            });

            this.selectedReason = ReportReasons.PlaceholderLabel;
            this.note = string.Empty;
            this.error = string.Empty;
            this.reportId = string.Empty;
            this.succeeded = false;
            this.NotifyAlso(
                nameof(this.TargetLabel),
                nameof(this.HasMessage),
                nameof(this.SelectedReason),
                nameof(this.Note),
                nameof(this.NoteCounter),
                nameof(this.Error),
                nameof(this.HasError),
                nameof(this.ReportId),
                nameof(this.Succeeded),
                nameof(this.ShowForm),
                nameof(this.ResultText));
            this.InputChanged();
            return UniTask.CompletedTask;
        }

        private bool CanSubmit() => this.open && this.pending == 0 && !this.succeeded && this.CurrentValidation().Length == 0;

        private UniTask SubmitAsync(CancellationToken cancellationToken)
        {
            if (!this.CanSubmit()) return UniTask.CompletedTask;

            var request = this.BuildRequest();
            return this.RunAsync(request, cancellationToken);
        }

        private ReportPlayerRequest BuildRequest()
        {
            var reason = ReportReasons.FindByLabel(this.selectedReason);
            return this.target.With(reason?.Id ?? string.Empty, this.note.Trim());
        }

        private string CurrentValidation()
        {
            if (this.target == null) return string.Empty;
            return Validate(this.BuildRequest(), this.client.UserId);
        }

        /// <summary>
        /// Runs the report call on the screen session's token with <see cref="Busy"/> set, then sets
        /// <see cref="Succeeded"/> and <see cref="ReportId"/> or <see cref="Error"/>. The session
        /// token is linked to the screen's lifetime, so closing the screen cancels the call and drops
        /// whatever it answers.
        /// </summary>
        private async UniTask RunAsync(ReportPlayerRequest request, CancellationToken cancellationToken)
        {
            var current = this.session;
            if (!this.open || current == null || cancellationToken.IsCancellationRequested) return;

            var token = current.Token;
            if (token.IsCancellationRequested) return;

            // A retry starts clean: the previous failure's line must not stay up while the call is in flight.
            this.Error = string.Empty;
            this.Begin();
            try
            {
                var id = await this.client.ReportAsync(request, token);
                if (token.IsCancellationRequested) return;

                this.reportId = id ?? string.Empty;
                this.Error = string.Empty;
                this.NotifyAlso(nameof(this.ReportId));
                this.Succeeded = true;
                this.NotifyAlso(nameof(this.ResultText));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The screen closed mid-call: nothing to report.
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                {
                    this.Log?.Invoke($"[Report] report call failed ({exception.GetType().Name}): {exception.Message}");
                    this.Error = DescribeError(exception);
                }
            }
            finally
            {
                // A call of an ended session no longer counts: EndSession already reset the count.
                if (ReferenceEquals(this.session, current)) this.End();
            }
        }

        private void InputChanged()
        {
            this.NotifyAlso(nameof(this.ValidationError), nameof(this.HasValidationError));
            this.Submit.RaiseCanExecuteChanged();
        }

        private void Begin()
        {
            this.pending++;
            if (this.pending == 1) this.BusyChanged();
        }

        private void End()
        {
            if (this.pending == 0) return;
            this.pending--;
            if (this.pending == 0) this.BusyChanged();
        }

        private void BusyChanged()
        {
            this.NotifyAlso(nameof(this.Busy));
            this.Submit.RaiseCanExecuteChanged();
        }

        private void EndSession()
        {
            var current = this.session;
            this.session = null;
            if (!this.open && current == null) return;

            this.open = false;

            if (current != null)
            {
                current.Cancel();
                current.Dispose();
            }

            if (this.pending != 0)
            {
                this.pending = 0;
                this.NotifyAlso(nameof(this.Busy));
            }

            this.Submit.RaiseCanExecuteChanged();
        }

        private static int Utf8Bytes(string value) => string.IsNullOrEmpty(value) ? 0 : Encoding.UTF8.GetByteCount(value);
    }
}
