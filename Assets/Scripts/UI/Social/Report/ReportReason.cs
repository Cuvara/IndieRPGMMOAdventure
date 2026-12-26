namespace Scripts.UI.Social.Report
{
    /// <summary>One reason the report screen offers: its wire id and its display text.</summary>
    public sealed class ReportReason
    {
        /// <param name="id">The wire value.</param>
        /// <param name="label">The display text.</param>
        public ReportReason(string id, string label)
        {
            this.Id = id;
            this.Label = label;
        }

        /// <summary>The wire value the server stores.</summary>
        public string Id { get; }

        /// <summary>The display text.</summary>
        public string Label { get; }
    }
}
