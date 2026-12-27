namespace Scripts.UI.Hud
{
    using Cuvara.UIToolkit.View;
    using Scripts.UI.Hud.SafeArea;
    using UnityEngine.UIElements;

    /// <summary>Shares the mounting lifecycle of the gameplay and HUD entry documents.</summary>
    public static class EntryDocument
    {
        public static DocumentSafeArea Mount(VisualElement documentRoot, BaseUIToolkitView view)
        {
            documentRoot.Add(view.Root);
            var safeArea = DocumentSafeArea.Attach(documentRoot);
            view.Show();
            return safeArea;
        }
    }
}
