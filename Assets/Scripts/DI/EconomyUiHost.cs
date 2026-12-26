namespace Scripts.DI
{
    using System;
    using Cuvara.UIToolkit.Managers;
    using Cuvara.UIToolkit.View;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// Runtime-only UI host. Currency content attaches to the existing game-hud element
    /// without changing its UXML or generated bindings. A small fallback hosts it while
    /// the ECS HUD is absent; shop layers use the existing gameplay panel settings.
    /// </summary>
    public sealed class EconomyUiHost : IDisposable
    {
        private readonly VisualElement screen = Layer("economy-screens");
        private readonly VisualElement hidden = Layer("economy-hidden");
        private readonly VisualElement overlay = Layer("economy-overlay");
        private readonly VisualElement fallbackHud = new VisualElement { name = "economy-hud-fallback" };
        private GameObject host;
        private VisualElement documentRoot;
        private float scanAfter;
        private bool disposed;

        public EconomyUiHost()
        {
            this.hidden.style.display = DisplayStyle.None;
            this.fallbackHud.style.position = Position.Absolute;
            this.fallbackHud.style.left = 12;
            this.fallbackHud.style.top = 12;
            this.Layers = new ViewLayers(new VisualElementViewLayer(this.screen),
                new VisualElementViewLayer(this.hidden), new VisualElementViewLayer(this.overlay));
        }

        public VisualElement CurrencyRoot { get; } = new VisualElement { name = "economy-currencies" };
        public ViewLayers Layers { get; }
        public bool CanShowScreens => !this.disposed && this.screen.panel != null;

        public void Start()
        {
            if (this.disposed || Application.isBatchMode) return;
            var settings = Resources.Load<PanelSettings>(GameplayPanelDriver.PanelSettingsResource);
            if (settings != null)
            {
                this.host = new GameObject("EconomyUI");
                this.host.SetActive(false);
                var document = this.host.AddComponent<UIDocument>();
                document.panelSettings = settings;
                document.sortingOrder = 20;
                this.host.SetActive(true);
                this.AttachLayers(document.rootVisualElement);
            }
            this.Pump();
        }

        public void Pump()
        {
            if (this.disposed || Application.isBatchMode || Time.unscaledTime < this.scanAfter) return;
            this.scanAfter = Time.unscaledTime + 0.25f;
            VisualElement hud = null;
            foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>())
            {
                var root = document.rootVisualElement;
                var candidate = root?.Q<VisualElement>("game-hud");
                if (candidate == null) continue;
                hud = candidate;
                if (this.documentRoot == null || this.documentRoot.panel == null) this.AttachLayers(root);
                break;
            }
            var parent = hud ?? (this.documentRoot?.panel != null ? this.fallbackHud : null);
            if (parent != null && this.CurrencyRoot.parent != parent) parent.Add(this.CurrencyRoot);
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.CurrencyRoot.RemoveFromHierarchy();
            this.screen.RemoveFromHierarchy();
            this.hidden.RemoveFromHierarchy();
            this.overlay.RemoveFromHierarchy();
            this.fallbackHud.RemoveFromHierarchy();
            if (this.host != null) UnityEngine.Object.Destroy(this.host);
            this.host = null;
            this.documentRoot = null;
        }

        private void AttachLayers(VisualElement root)
        {
            if (root == null) return;
            this.documentRoot = root;
            root.Add(this.fallbackHud);
            root.Add(this.screen);
            root.Add(this.hidden);
            root.Add(this.overlay);
            Scripts.UI.Hud.SafeArea.DocumentSafeArea.Attach(root);
        }

        private static VisualElement Layer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            return layer;
        }
    }
}
