namespace TestLab
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>Outcome of the asynchronous push or pop a <see cref="IScreenCaptureHost"/> started.</summary>
    public enum ScreenOpStatus
    {
        Pending,
        Done,
        Failed,
    }

    /// <summary>
    /// What <see cref="ScreenCaptureSequence"/> needs from the game: open a screen, report when the
    /// open or close has finished, take the picture, close the screen. Kept this small so the
    /// sequencing is tested with a fake and no scene.
    /// </summary>
    public interface IScreenCaptureHost
    {
        /// <summary>
        /// Starts opening the screen with this key, with <paramref name="model"/> as its string model
        /// when that is not null. False (and <paramref name="error"/>) when it cannot, including a
        /// model for a screen that does not take a string.
        /// </summary>
        bool TryPush(string key, string model, out string error);

        /// <summary>State of the push or pop started last. <see cref="ScreenOpStatus.Done"/> when none is in flight.</summary>
        ScreenOpStatus Poll(out string error);

        /// <summary>Takes a labelled screenshot. The file is written at the end of the frame it is called in.</summary>
        void Capture(string label);

        /// <summary>Starts closing the top screen. False (and <paramref name="error"/>) when it cannot.</summary>
        bool TryPop(out string error);
    }

    /// <summary>
    /// Opens each queued screen, waits for it to render, captures it and closes it again, one
    /// screen at a time. Driven by calling <see cref="Step"/> once per frame; it never throws.
    /// </summary>
    /// <remarks>
    /// Per screen: frame k starts the push; once the push has completed it waits
    /// <c>holdFrames</c> whole frames (at least one, so the screen has been rendered); it captures;
    /// and it pops on a LATER frame than the capture, because <c>ScreenCapture.CaptureScreenshot</c>
    /// writes at the end of the frame it was called in and a pop in that same frame would take the
    /// screen away first. An unknown key or a failed push or pop is reported through the sink as
    /// <see cref="ErrorEvent"/> and skipped. The label is built from the key only: a model (an id)
    /// stays out of the file name.
    /// </remarks>
    public sealed class ScreenCaptureSequence
    {
        public const string OpenEvent = "screen_open";
        public const string CloseEvent = "screen_close";
        public const string ErrorEvent = "screen_error";

        private enum Phase
        {
            Idle,
            Pushing,
            Holding,
            Captured,
            Popping,
        }

        private readonly IScreenCaptureHost host;
        private readonly Action<string, string, string> sink;
        private readonly int holdFrames;
        private readonly Queue<ScreenRequest> queue = new Queue<ScreenRequest>();

        private Phase phase = Phase.Idle;
        private string current;
        private int held;
        private bool captureFailed;

        /// <param name="host">The game side.</param>
        /// <param name="sink">Receives <c>(event kind, key, detail)</c>; detail is null except for errors.</param>
        /// <param name="holdFrames">Whole frames between the push completing and the capture; at least 1.</param>
        public ScreenCaptureSequence(IScreenCaptureHost host, Action<string, string, string> sink, int holdFrames = 1)
        {
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.sink = sink ?? ((kind, key, detail) => { });
            this.holdFrames = Math.Max(1, holdFrames);
        }

        /// <summary>Screens captured and closed again without an error.</summary>
        public int Completed { get; private set; }

        /// <summary>Screens skipped because of an error.</summary>
        public int Failed { get; private set; }

        /// <summary>The key being worked on, or null between screens.</summary>
        public string Current => this.current;

        /// <summary>True while a screen is in progress or queued.</summary>
        public bool Active => this.phase != Phase.Idle || this.queue.Count > 0;

        /// <summary>
        /// Adds a screen to the end of the queue, written <c>key</c> or <c>key=model</c>
        /// (<see cref="ScreenRequest.Parse"/>). Blank entries are ignored; a malformed one is queued and
        /// reported as <see cref="ErrorEvent"/> when its turn comes.
        /// </summary>
        public void Enqueue(string entry)
        {
            if (!string.IsNullOrWhiteSpace(entry))
            {
                this.queue.Enqueue(ScreenRequest.Parse(entry));
            }
        }

        /// <summary>Adds a screen with an explicit model (the plan action's two fields). A blank key is ignored; a blank model means none.</summary>
        public void Enqueue(string key, string model)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                this.queue.Enqueue(ScreenRequest.Of(key, model));
            }
        }

        /// <summary>The screenshot label for a key: <c>screen-</c> plus the key, any character unsafe in a file name replaced by <c>_</c>.</summary>
        public static string LabelFor(string key)
        {
            var sb = new StringBuilder("screen-", 7 + (key?.Length ?? 0));
            foreach (char c in key ?? string.Empty)
            {
                bool safe = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                sb.Append(safe ? c : '_');
            }

            return sb.ToString();
        }

        /// <summary>Advances by at most one stage. Call once per frame.</summary>
        public void Step()
        {
            switch (this.phase)
            {
                case Phase.Idle:
                    this.StartNext();
                    break;

                case Phase.Pushing:
                    this.StepPushing();
                    break;

                case Phase.Holding:
                    this.held++;
                    if (this.held >= this.holdFrames)
                    {
                        this.Capture();
                    }

                    break;

                case Phase.Captured:
                    // A frame after the capture call: the screenshot has been written by now.
                    this.StartPop();
                    break;

                case Phase.Popping:
                    this.StepPopping();
                    break;
            }
        }

        private void StartNext()
        {
            while (this.queue.Count > 0)
            {
                ScreenRequest request = this.queue.Dequeue();
                string key = request.Key;
                string error;
                bool started;
                if (request.Error != null)
                {
                    this.Fail(key, "push: " + request.Error);
                    continue;
                }

                try
                {
                    started = this.host.TryPush(key, request.Model, out error);
                }
                catch (Exception ex)
                {
                    started = false;
                    error = ex.GetType().Name + ": " + ex.Message;
                }

                if (started)
                {
                    this.current = key;
                    this.phase = Phase.Pushing;
                    return;
                }

                this.Fail(key, "push: " + error);
            }
        }

        private void StepPushing()
        {
            var status = this.Poll(out string error);
            if (status == ScreenOpStatus.Pending)
            {
                return;
            }

            if (status == ScreenOpStatus.Failed)
            {
                this.Fail(this.current, "push: " + error);
                this.Reset();
                return;
            }

            this.sink(OpenEvent, this.current, null);
            this.held = 0;
            this.phase = Phase.Holding;
        }

        private void Capture()
        {
            try
            {
                this.host.Capture(LabelFor(this.current));
            }
            catch (Exception ex)
            {
                // Still close the screen: leaving it open would sit on top of every later capture.
                this.captureFailed = true;
                this.Fail(this.current, "capture: " + ex.GetType().Name + ": " + ex.Message);
            }

            this.phase = Phase.Captured;
        }

        private void StartPop()
        {
            string error;
            bool started;
            try
            {
                started = this.host.TryPop(out error);
            }
            catch (Exception ex)
            {
                started = false;
                error = ex.GetType().Name + ": " + ex.Message;
            }

            if (!started)
            {
                this.Fail(this.current, "pop: " + error);
                this.Reset();
                return;
            }

            this.phase = Phase.Popping;
        }

        private void StepPopping()
        {
            var status = this.Poll(out string error);
            if (status == ScreenOpStatus.Pending)
            {
                return;
            }

            if (status == ScreenOpStatus.Failed)
            {
                this.Fail(this.current, "pop: " + error);
                this.Reset();
                return;
            }

            this.sink(CloseEvent, this.current, null);
            if (!this.captureFailed)
            {
                this.Completed++;
            }

            this.Reset();
        }

        private ScreenOpStatus Poll(out string error)
        {
            try
            {
                return this.host.Poll(out error);
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return ScreenOpStatus.Failed;
            }
        }

        private void Fail(string key, string detail)
        {
            this.Failed++;
            this.sink(ErrorEvent, key, detail);
        }

        private void Reset()
        {
            this.phase = Phase.Idle;
            this.current = null;
            this.held = 0;
            this.captureFailed = false;
        }
    }
}
