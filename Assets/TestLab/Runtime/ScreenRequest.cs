namespace TestLab
{
    using System;

    /// <summary>
    /// One screen to capture: its registered asset key and, optionally, the string model it is
    /// opened with. Written <c>key</c> or <c>key=model</c> on the command line
    /// (<c>-testlab-open-screens Shop=vendor_01</c>); the plan action <c>open_screen</c> carries the
    /// two as separate fields.
    /// </summary>
    public readonly struct ScreenRequest
    {
        public ScreenRequest(string key, string model, string error)
        {
            this.Key = key;
            this.Model = model;
            this.Error = error;
        }

        /// <summary>The screen's asset key; for an unparseable entry, the raw text.</summary>
        public string Key { get; }

        /// <summary>The model to push the screen with, or null when none was given.</summary>
        public string Model { get; }

        /// <summary>Why the entry cannot be opened, or null when it can.</summary>
        public string Error { get; }

        /// <summary>
        /// Parses <c>key</c> or <c>key=model</c>. The text is split at the FIRST <c>=</c>, so a model
        /// may itself contain <c>=</c>; key and model are trimmed. A model cannot contain a comma
        /// (the list separator). <c>Shop=</c> (empty model) and <c>=x</c> (empty key) are errors,
        /// not silently opened without a model: a typo must not capture the wrong thing.
        /// </summary>
        public static ScreenRequest Parse(string entry)
        {
            string text = (entry ?? string.Empty).Trim();
            int eq = text.IndexOf('=');
            if (eq < 0)
            {
                return new ScreenRequest(text, null, null);
            }

            string key = text.Substring(0, eq).Trim();
            string model = text.Substring(eq + 1).Trim();
            if (key.Length == 0)
            {
                return new ScreenRequest(text, null, "screen entry '" + text + "' has an empty key before '='");
            }

            if (model.Length == 0)
            {
                return new ScreenRequest(key, null, "screen '" + key + "' has an empty model after '='");
            }

            return new ScreenRequest(key, model, null);
        }

        /// <summary>A request from the plan action's two fields; a blank model means none.</summary>
        public static ScreenRequest Of(string key, string model) =>
            new ScreenRequest((key ?? string.Empty).Trim(), string.IsNullOrWhiteSpace(model) ? null : model.Trim(), null);

        public override string ToString() => this.Model == null ? this.Key : this.Key + "=" + this.Model;
    }
}
