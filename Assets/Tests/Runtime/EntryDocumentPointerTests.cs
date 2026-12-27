#if UNITY_EDITOR
namespace Tests.Runtime
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Account;
    using Scripts.UI.Hud;
    using Scripts.UI.Hud.SafeArea;
    using Scripts.UI.Settings;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;

    /// <summary>Real pointer picking across the two shipped entry documents sharing one panel.</summary>
    public sealed class EntryDocumentPointerTests
    {
        private const int Width = 720;
        private const int Height = 1600;
        private const int MaxSettleFrames = 60;
        private readonly List<GameObject> hosts = new List<GameObject>();
        private readonly List<DocumentSafeArea> safeAreas = new List<DocumentSafeArea>();
        private PanelSettings panelSettings;
        private RenderTexture targetTexture;
        private SettingsEntryView settingsView;
        private AccountEntryView accountView;
        private RecordingSettingsOpener settingsOpener;
        private int accountOpenCount;

        [TearDown]
        public void TearDown()
        {
            this.settingsView?.DestroySelf();
            this.accountView?.DestroySelf();
            foreach (var safeArea in this.safeAreas) safeArea.Dispose();
            this.safeAreas.Clear();
            foreach (var host in this.hosts) UnityEngine.Object.DestroyImmediate(host);
            this.hosts.Clear();
            if (this.panelSettings != null) UnityEngine.Object.DestroyImmediate(this.panelSettings);
            if (this.targetTexture != null) UnityEngine.Object.DestroyImmediate(this.targetTexture);
            this.settingsView = null;
            this.accountView = null;
            this.panelSettings = null;
            this.targetTexture = null;
            this.settingsOpener = null;
            this.accountOpenCount = 0;
        }

        [UnityTest]
        public IEnumerator SettingsCreatedFirst_BothEntriesReceiveOnePointerClick_EmptySpacePassesThrough() =>
            this.AssertPointerRouting(settingsFirst: true);

        [UnityTest]
        public IEnumerator AccountCreatedFirst_BothEntriesReceiveOnePointerClick_EmptySpacePassesThrough() =>
            this.AssertPointerRouting(settingsFirst: false);

        private IEnumerator AssertPointerRouting(bool settingsFirst) => UniTask.ToCoroutine(async () =>
        {
            this.BuildStack(settingsFirst);
            var settingsButton = this.settingsView.Root.Q<Button>("open-settings");
            var accountButton = this.accountView.Root.Q<Button>("open");
            Assert.That(settingsButton, Is.Not.Null);
            Assert.That(accountButton, Is.Not.Null);
            await SettleUntil(() => Ready(settingsButton) && Ready(accountButton));
            Assert.That(Ready(settingsButton), Is.True, "the Settings entry must finish binding and layout");
            Assert.That(Ready(accountButton), Is.True, "the Account entry must finish binding and layout");

            var panel = settingsButton.panel;
            Assert.That(panel, Is.Not.Null);
            Assert.That(accountButton.panel, Is.SameAs(panel), "both UIDocuments must share the real runtime panel");
            var settingsPosition = settingsButton.worldBound.center;
            var accountPosition = accountButton.worldBound.center;
            Assert.That(panel.visualTree.worldBound.Contains(settingsPosition), Is.True,
                "the rendered Settings center must be inside the 720x1600 panel");
            Assert.That(panel.visualTree.worldBound.Contains(accountPosition), Is.True,
                "the rendered Account center must be inside the 720x1600 panel");

            var settingsPick = panel.Pick(settingsPosition);
            SendPointerClick(panel, settingsPosition);
            await UniTask.Yield();
            var accountPick = panel.Pick(accountPosition);
            SendPointerClick(panel, accountPosition);
            await UniTask.Yield();

            var emptyPosition = new Vector2(Width / 2f, Height / 2f);
            Assert.That(settingsButton.worldBound.Contains(emptyPosition), Is.False);
            Assert.That(accountButton.worldBound.Contains(emptyPosition), Is.False);
            var emptyPick = panel.Pick(emptyPosition);
            SendPointerClick(panel, emptyPosition);
            await UniTask.Yield();

            // Collect both routing failures even when the first document is occluded.
            // Unity's NUnit (3.5) has no Assert.Multiple, so gather them by hand.
            var failures = new List<string>();
            if (!ReferenceEquals(settingsPick, settingsButton))
                failures.Add($"Settings center picked {Describe(settingsPick)} instead of its button");
            if (this.settingsOpener.OpenCount != 1)
                failures.Add($"one real pointer click must invoke the Settings opener exactly once (was {this.settingsOpener.OpenCount})");
            if (!ReferenceEquals(accountPick, accountButton))
                failures.Add($"Account center picked {Describe(accountPick)} instead of its button");
            if (this.accountOpenCount != 1)
                failures.Add($"one real pointer click must invoke the Account delegate exactly once (was {this.accountOpenCount})");
            if (this.IsEntryElement(emptyPick))
                failures.Add($"empty space picked {Describe(emptyPick)}: an entry must not block the world");
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        });

        private void BuildStack(bool settingsFirst)
        {
            var settings = Resources.Load<PanelSettings>(SettingsEntryPoint.PanelSettingsResource);
            Assert.That(settings, Is.Not.Null, "Resources/GameplayPanelSettings must be shipped");
            this.panelSettings = UnityEngine.Object.Instantiate(settings);
            this.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            this.panelSettings.scale = 1;
            // A fixed render target keeps both lower buttons inside the real panel even
            // when the Editor Game view or the CI display is shorter than the phone.
            this.targetTexture = new RenderTexture(Width, Height, 0);
            this.panelSettings.targetTexture = this.targetTexture;
            this.settingsOpener = new RecordingSettingsOpener();
            if (settingsFirst)
            {
                this.MountSettings();
                this.MountAccount();
            }
            else
            {
                this.MountAccount();
                this.MountSettings();
            }
        }

        private void MountSettings()
        {
            var documentRoot = this.CreateDocument("settings-entry-document");
            var layout = Resources.Load<VisualTreeAsset>(SettingsEntryView.AssetKey);
            Assert.That(layout, Is.Not.Null, "the shipped Settings/SettingsEntry UXML must load");
            this.settingsView = new SettingsEntryView(layout);
            this.settingsView.Root.name = "settings-entry-view";
            var viewModel = new SettingsEntryViewModel(this.settingsOpener);
            this.settingsView.Bind(viewModel);
            viewModel.Refresh(true);
            this.safeAreas.Add(EntryDocument.Mount(documentRoot, this.settingsView));
        }

        private void MountAccount()
        {
            var documentRoot = this.CreateDocument("account-entry-document");
            var layout = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Assets/UI/Account/AccountEntry.uxml");
            Assert.That(layout, Is.Not.Null, "the shipped AccountEntry UXML must load");
            this.accountView = new AccountEntryView(layout);
            this.accountView.Root.name = "account-entry-view";
            var viewModel = new AccountEntryViewModel(() =>
            {
                this.accountOpenCount++;
                return UniTask.CompletedTask;
            });
            this.accountView.Bind(viewModel);
            this.safeAreas.Add(EntryDocument.Mount(documentRoot, this.accountView));
            viewModel.Refresh(true);
        }

        private VisualElement CreateDocument(string name)
        {
            var host = new GameObject(name);
            this.hosts.Add(host);
            host.SetActive(false);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = this.panelSettings;
            document.sortingOrder = SettingsEntryPoint.SortingOrder;
            host.SetActive(true);
            var root = document.rootVisualElement;
            root.name = name;
            root.style.width = Width;
            root.style.height = Height;
            root.pickingMode = PickingMode.Ignore;
            return root;
        }

        private bool IsEntryElement(VisualElement picked) => picked != null
            && (picked == this.settingsView.Root || this.settingsView.Root.Contains(picked)
                || picked == this.accountView.Root || this.accountView.Root.Contains(picked));

        private static bool Ready(Button button) => button.panel != null && button.enabledInHierarchy
            && button.resolvedStyle.display == DisplayStyle.Flex
            && button.worldBound.width > 0 && button.worldBound.height > 0;

        private static string Describe(VisualElement element) => element == null ? "<none>"
            : $"{element.GetType().Name} '{element.name}' ({element.pickingMode})";

        private static async UniTask SettleUntil(Func<bool> condition)
        {
            for (var i = 0; i < 3; i++) await UniTask.Yield();
            for (var i = 0; i < MaxSettleFrames && !condition(); i++) await UniTask.Yield();
        }

        private static void SendPointerClick(IPanel panel, Vector2 position)
        {
            // Leave target unset: Unity 6000.6.7f1 dispatch picks under the pointer.
            // Sending directly to a Button or NavigationSubmitEvent would miss this bug.
            var downEvent = new Event { type = EventType.MouseDown, button = 0,
                mousePosition = position, clickCount = 1 };
            using (var down = PointerDownEvent.GetPooled(downEvent)) panel.visualTree.SendEvent(down);
            var upEvent = new Event { type = EventType.MouseUp, button = 0,
                mousePosition = position, clickCount = 1 };
            using (var up = PointerUpEvent.GetPooled(upEvent)) panel.visualTree.SendEvent(up);
        }

        [Test]
        public void DiagnosticFormatter_ReportsOccludingElementAndItsDocument()
        {
            var panel = new VisualElement();
            var document = new VisualElement { name = "account-entry-document" };
            var safeArea = new VisualElement { name = "safe-area-content" };
            var occluder = new TemplateContainer();
            panel.Add(document);
            document.Add(safeArea);
            safeArea.Add(occluder);

            Assert.That(SettingsTapDiagnostic.Format(new Vector2(80, 1450), occluder, panel, new Button()),
                Is.EqualTo("[Settings] first tap at (80, 1450) picked TemplateContainer in account-entry-document (entry button hit: False)"));
        }

        [Test]
        public void DiagnosticFormatter_ReportsEntryButtonDescendantAsAHit()
        {
            var panel = new VisualElement();
            var document = new VisualElement { name = "settings-entry-document" };
            var button = new Button { name = "open-settings" };
            var label = new Label { name = "caption" };
            panel.Add(document);
            document.Add(button);
            button.Add(label);

            Assert.That(SettingsTapDiagnostic.Format(new Vector2(80.5f, 1450.25f), label, panel, button),
                Is.EqualTo("[Settings] first tap at (80.5, 1450.25) picked caption in settings-entry-document (entry button hit: True)"));
        }

        [Test]
        public void DiagnosticFormatter_ReportsNoPickedElement()
        {
            Assert.That(SettingsTapDiagnostic.Format(Vector2.zero, null, new VisualElement(), new Button()),
                Is.EqualTo("[Settings] first tap at (0, 0) picked <none> in <none> (entry button hit: False)"));
        }

        private sealed class RecordingSettingsOpener : ISettingsScreenOpener
        {
            public int OpenCount { get; private set; }
            public void Open() => this.OpenCount++;
        }
    }
}
#endif
