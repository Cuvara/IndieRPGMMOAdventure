namespace Scripts.UI.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Core;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.Theme;
    using Cysharp.Threading.Tasks;
    using Scripts.UI.Hud;
    using Scripts.UI.Hud.SafeArea;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// Owns the safe-area HUD document below navigator order 20. The DI assembly adapts
    /// Start/Tick to VContainer; this UI assembly intentionally has no VContainer dependency.
    /// The constructor touches no Unity objects. Batchmode remains headless.
    /// </summary>
    public sealed class SettingsEntryPoint : IDisposable
    {
        public const int SortingOrder = 10;
        public const string PanelSettingsResource = "GameplayPanelSettings";
        private readonly ISettingsSession session;
        private readonly ISettingsScreenOpener opener;
        private readonly IVisualTreeAssetLoader loader;
        private readonly ICuvaraThemeService theme;
        private readonly IScreenNavigator navigator;
        private readonly SettingsModel settings;
        private readonly ISettingsRuntime runtime;
        private readonly HashSet<VisualElement> themedScreens = new HashSet<VisualElement>();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private GameObject host;
        private VisualElement documentRoot;
        private VisualElement tapDiagnosticRoot;
        private DocumentSafeArea safeArea;
        private SettingsEntryView view;
        private SettingsEntryViewModel viewModel;
        private bool started;
        private bool disposed;

        public SettingsEntryPoint(ISettingsSession session, ISettingsScreenOpener opener,
            IVisualTreeAssetLoader loader, ICuvaraThemeService theme, IScreenNavigator navigator,
            SettingsModel settings, ISettingsRuntime runtime)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.opener = opener ?? throw new ArgumentNullException(nameof(opener));
            this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
            this.theme = theme ?? throw new ArgumentNullException(nameof(theme));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public void Start()
        {
            if (this.disposed || this.started || Application.isBatchMode) return;
            this.started = true;
            SettingsRuntime.ApplySavedPreferences(this.settings, this.runtime);
            this.navigator.ScreenActivated += this.OnScreenActivated;
            var settings = Resources.Load<PanelSettings>(PanelSettingsResource);
            if (settings == null)
            {
                Debug.LogWarning("[Settings] HUD entry unavailable: panel settings missing.");
                return;
            }
            this.CreateAsync(settings, this.lifetime.Token).Forget();
        }

        public void Tick() => this.viewModel?.Refresh(this.session.HasSession);

        private async UniTask CreateAsync(PanelSettings settings, CancellationToken token)
        {
            try
            {
                var layout = await this.loader.LoadAsync(SettingsEntryView.AssetKey);
                if (this.disposed || token.IsCancellationRequested) return;
                if (layout == null) throw new InvalidOperationException("Settings entry layout missing.");
                this.host = new GameObject("SettingsEntry");
                this.host.SetActive(false);
                var document = this.host.AddComponent<UIDocument>();
                document.panelSettings = settings;
                document.sortingOrder = SortingOrder;
                this.host.SetActive(true);
                this.documentRoot = document.rootVisualElement;
                this.documentRoot.pickingMode = PickingMode.Ignore;
                this.theme.Apply(this.documentRoot);
                this.view = new SettingsEntryView(layout);
                this.viewModel = new SettingsEntryViewModel(this.opener);
                this.view.Bind(this.viewModel);
                this.Tick();
                this.safeArea = EntryDocument.Mount(this.documentRoot, this.view);
                // Temporary first-tap diagnostic; removable after the device check.
                this.tapDiagnosticRoot = this.documentRoot.panel?.visualTree;
                this.tapDiagnosticRoot?.RegisterCallback<PointerDownEvent>(this.OnFirstPointerDown,
                    TrickleDown.TrickleDown);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                this.ReleaseView();
                Debug.LogWarning($"[Settings] HUD entry unavailable ({exception.GetType().Name}).");
            }
        }

        public void Dispose()
        {
            if (this.disposed) return;
            this.disposed = true;
            this.navigator.ScreenActivated -= this.OnScreenActivated;
            foreach (var root in this.themedScreens) this.theme.Remove(root);
            this.themedScreens.Clear();
            this.lifetime.Cancel();
            this.lifetime.Dispose();
            this.ReleaseView();
        }

        private void OnScreenActivated(IUIToolkitScreen screen)
        {
            // Theme roots are presentation resources: keep them out of the ViewModel and
            // release the registration with the same ViewBindings that owns the inputs.
            if (!(screen is SettingsViewModel) || !(screen.View is SettingsView settingsView)
                || settingsView.Bindings == null || !this.themedScreens.Add(settingsView.Root)) return;
            var root = settingsView.Root;
            this.theme.Apply(root);
            settingsView.Bindings.Add(new ReleaseAction(() =>
            {
                if (this.themedScreens.Remove(root)) this.theme.Remove(root);
            }));
        }

        private sealed class ReleaseAction : IDisposable
        {
            private Action release;
            public ReleaseAction(Action release) => this.release = release;
            public void Dispose()
            {
                var action = this.release;
                this.release = null;
                action?.Invoke();
            }
        }

        private void OnFirstPointerDown(PointerDownEvent evt)
        {
            var panelRoot = this.tapDiagnosticRoot;
            this.ReleaseTapDiagnostic();
            var picked = panelRoot.panel.Pick(evt.position);
            Debug.Log(SettingsTapDiagnostic.FormatPicked(picked));
            Debug.Log(SettingsTapDiagnostic.Format(evt.position, picked, panelRoot,
                this.view.Root.Q<Button>("open-settings")));
        }

        private void ReleaseTapDiagnostic()
        {
            this.tapDiagnosticRoot?.UnregisterCallback<PointerDownEvent>(this.OnFirstPointerDown,
                TrickleDown.TrickleDown);
            this.tapDiagnosticRoot = null;
        }

        private void ReleaseView()
        {
            this.ReleaseTapDiagnostic();
            this.view?.DestroySelf();
            this.view = null;
            this.viewModel = null;
            this.safeArea?.Dispose();
            this.safeArea = null;
            if (this.documentRoot != null) this.theme.Remove(this.documentRoot);
            this.documentRoot = null;
            if (this.host != null) UnityEngine.Object.Destroy(this.host);
            this.host = null;
        }
    }
}
