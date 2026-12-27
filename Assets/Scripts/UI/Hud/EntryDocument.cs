namespace Scripts.UI.Hud
{
    using Cuvara.UIToolkit.View;
    using Scripts.UI.Hud.SafeArea;
    using UnityEngine.UIElements;

    /// <summary>Shares the mounting lifecycle of the gameplay and HUD entry documents.</summary>
    public static class EntryDocument
    {
        /// <remarks>
        /// Show resets the root's picking mode to Position, so set Ignore afterwards.
        /// A full-screen root at Position swallows taps aimed at another document on
        /// the same panel: Settings never received clicks while Secure account did.
        /// Keep the always-on entry root pass-through so only its controls (Buttons) take picks.
        /// </remarks>
        public static DocumentSafeArea Mount(VisualElement documentRoot, BaseUIToolkitView view)
        {
            documentRoot.Add(view.Root);
            var safeArea = DocumentSafeArea.Attach(documentRoot);
            view.Show();
            view.Root.pickingMode = PickingMode.Ignore;
            return safeArea;
        }
    }
}
