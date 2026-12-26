namespace Scripts.UI.Social.Report
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The fixed list of reasons the report screen offers. <see cref="ReportReason.Id"/> is the wire
    /// value the server stores; the label is the screen's own text.
    /// </summary>
    public static class ReportReasons
    {
        /// <summary>Wire value: unwanted advertising or repeated messages.</summary>
        public const string Spam = "spam";

        /// <summary>Wire value: harassment or abuse.</summary>
        public const string Harassment = "harassment";

        /// <summary>Wire value: cheating or exploiting.</summary>
        public const string Cheating = "cheating";

        /// <summary>Wire value: an offensive player name.</summary>
        public const string OffensiveName = "offensive_name";

        /// <summary>Wire value: anything else; the note says what.</summary>
        public const string Other = "other";

        /// <summary>The first dropdown entry. It is not a reason: choosing it means "nothing chosen yet".</summary>
        public const string PlaceholderLabel = "Choose a reason...";

        /// <summary>The reasons, in the order the dropdown shows them.</summary>
        public static readonly IReadOnlyList<ReportReason> All = new[]
        {
            new ReportReason(Spam, "Spam"),
            new ReportReason(Harassment, "Harassment or abuse"),
            new ReportReason(Cheating, "Cheating"),
            new ReportReason(OffensiveName, "Offensive name"),
            new ReportReason(Other, "Other"),
        };

        /// <summary>The dropdown choices: <see cref="PlaceholderLabel"/> first, then each reason's label.</summary>
        public static IReadOnlyList<string> ChoiceLabels { get; } = BuildChoiceLabels();

        /// <summary>The reason with this wire id, or null.</summary>
        public static ReportReason FindById(string id)
        {
            foreach (var reason in All)
            {
                if (string.Equals(reason.Id, id, StringComparison.Ordinal)) return reason;
            }

            return null;
        }

        /// <summary>The reason shown with this label, or null (also for <see cref="PlaceholderLabel"/>).</summary>
        public static ReportReason FindByLabel(string label)
        {
            foreach (var reason in All)
            {
                if (string.Equals(reason.Label, label, StringComparison.Ordinal)) return reason;
            }

            return null;
        }

        private static IReadOnlyList<string> BuildChoiceLabels()
        {
            var labels = new List<string>(All.Count + 1) { PlaceholderLabel };
            foreach (var reason in All) labels.Add(reason.Label);
            return labels;
        }
    }
}
