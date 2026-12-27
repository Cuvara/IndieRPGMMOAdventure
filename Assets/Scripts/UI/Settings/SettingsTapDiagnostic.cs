namespace Scripts.UI.Settings
{
    using System.Globalization;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>Temporary first-tap diagnostic; removable after the device check.</summary>
    public static class SettingsTapDiagnostic
    {
        public static string FormatPicked(VisualElement picked) =>
            $"[Settings] picked {Describe(picked)} ({picked?.pickingMode ?? PickingMode.Ignore})";

        public static string Format(Vector2 position, VisualElement picked, VisualElement panelRoot,
            VisualElement entryButton)
        {
            var documentRoot = picked;
            while (documentRoot?.parent != null && documentRoot.parent != panelRoot)
                documentRoot = documentRoot.parent;
            if (documentRoot == panelRoot) documentRoot = null;

            var entryHit = entryButton != null && picked != null
                && (picked == entryButton || entryButton.Contains(picked));
            return string.Format(CultureInfo.InvariantCulture,
                "[Settings] first tap at ({0:0.###}, {1:0.###}) picked {2} in {3} (entry button hit: {4})",
                position.x, position.y, Describe(picked), Describe(documentRoot), entryHit);
        }

        private static string Describe(VisualElement element) => element == null ? "<none>"
            : string.IsNullOrEmpty(element.name) ? element.GetType().Name : element.name;
    }
}
