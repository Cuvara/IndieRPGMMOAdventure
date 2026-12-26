namespace Tests.Runtime
{
    using System.Collections;
    using System.Threading;
    using System.Threading.Tasks;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.Session;
    using Scripts.UI.Session;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.UIElements;

    /// <summary>
    /// Exercises the session overlay's property and command bindings on a live UIDocument,
    /// following the UIToolkit MVVM testing convention rather than reading only the ViewModel.
    /// </summary>
    public class SessionStatusViewBindingTests
    {
        private const int MaxSettleFrames = 60;
        private const int ReleasedObservationFrames = 6;

        private GameObject documentObject;
        private PanelSettings panelSettings;
        private VisualElement panelRoot;
        private SessionStatusView view;
        private SessionStatusViewModel viewModel;
        private SessionRecovery recovery;
        private FakeEndpoint endpoint;
        private Label caption;
        private Button retry;

        [TearDown]
        public void TearDown()
        {
            this.view?.DestroySelf();
            this.viewModel?.Dispose();
            if (this.documentObject != null) Object.DestroyImmediate(this.documentObject);
            if (this.panelSettings != null) Object.DestroyImmediate(this.panelSettings);

            this.view = null;
            this.viewModel = null;
            this.documentObject = null;
            this.panelSettings = null;
            this.panelRoot = null;
            this.recovery = null;
            this.endpoint = null;
            this.caption = null;
            this.retry = null;
            LogAssert.ignoreFailingMessages = false;
        }

        private void BuildBoundPanel()
        {
            // Match the other live-panel fixtures: a generated PanelSettings has no theme
            // stylesheet. Binding behavior is checked on the elements below.
            LogAssert.ignoreFailingMessages = true;
            this.panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            this.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            this.documentObject = new GameObject(nameof(SessionStatusViewBindingTests));
            this.documentObject.SetActive(false);
            var document = this.documentObject.AddComponent<UIDocument>();
            document.panelSettings = this.panelSettings;
            this.documentObject.SetActive(true);

            this.panelRoot = document.rootVisualElement;
            Assert.That(this.panelRoot, Is.Not.Null, "The UIDocument produced no root element.");
            this.panelRoot.style.width = 800;
            this.panelRoot.style.height = 600;

            this.endpoint = new FakeEndpoint();
            this.recovery = new SessionRecovery(async cancellationToken =>
            {
                var flow = new MainSessionFlow();
                await flow.RunAsync(this.endpoint, "binding-test", "map_01", false, null, null,
                    _ => { }, _ => { }, cancellationToken);
                return flow;
            });
            this.viewModel = new SessionStatusViewModel(this.recovery, CancellationToken.None);
            this.view = new SessionStatusView();
            this.panelRoot.Add(this.view.Root);
            this.view.Show();
            this.caption = this.view.Root.Q<Label>(SessionStatusView.CaptionName);
            this.retry = this.view.Root.Q<Button>(SessionStatusView.RetryName);
            Assert.That(this.caption, Is.Not.Null, "The overlay must contain its named caption.");
            Assert.That(this.retry, Is.Not.Null, "The overlay must contain its named Retry button.");
            Assert.That(this.view.Root.panel, Is.Not.Null, "The overlay must be attached to a live panel.");
            this.view.Bind(this.viewModel);
        }

        private async UniTask AssertPresentationAfterUpdates(
            string state, string expectedCaption, DisplayStyle rootDisplay, DisplayStyle retryDisplay, bool retryEnabled)
        {
            for (var frame = 0; frame < MaxSettleFrames; ++frame)
            {
                await UniTask.NextFrame();
                if (this.caption.text == expectedCaption
                    && this.view.Root.resolvedStyle.display == rootDisplay
                    && this.retry.resolvedStyle.display == retryDisplay
                    && this.retry.enabledSelf == retryEnabled) break;
            }

            var context = $"{state}: bindings did not reach the expected presentation within {MaxSettleFrames} frames.";
            Assert.That(this.caption.text, Is.EqualTo(expectedCaption), context + " Caption binding.");
            Assert.That(this.view.Root.resolvedStyle.display, Is.EqualTo(rootDisplay), context + " Root visibility binding.");
            Assert.That(this.retry.resolvedStyle.display, Is.EqualTo(retryDisplay), context + " Retry visibility binding.");
            Assert.That(this.retry.enabledSelf, Is.EqualTo(retryEnabled), context + " Retry command availability.");
        }

        private static void Click(Button button)
        {
            // Follow the keyboard/gamepad activation path, without pointer coordinates.
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator StatusChanges_UpdateTheCaptionAndRootAndRetryVisibility() => UniTask.ToCoroutine(async () =>
        {
            this.BuildBoundPanel();
            await this.AssertPresentationAfterUpdates("initial active", string.Empty, DisplayStyle.None, DisplayStyle.None, false);

            this.recovery.ConnectRetrying(2, 5);
            await this.AssertPresentationAfterUpdates("connecting", "Connecting... (attempt 2)", DisplayStyle.Flex, DisplayStyle.None, false);

            this.recovery.ConnectRetrying(3, 5);
            await this.AssertPresentationAfterUpdates("next connecting attempt", "Connecting... (attempt 3)", DisplayStyle.Flex, DisplayStyle.None, false);

            this.recovery.Ended("gateway unreachable");
            await this.AssertPresentationAfterUpdates("ended", "Disconnected: gateway unreachable", DisplayStyle.Flex, DisplayStyle.Flex, true);

            this.recovery.Ended("client update required", retryable: false);
            await this.AssertPresentationAfterUpdates("non-retryable end", "Disconnected: client update required", DisplayStyle.Flex, DisplayStyle.None, false);

            this.recovery.InWorld();
            await this.AssertPresentationAfterUpdates("active again", string.Empty, DisplayStyle.None, DisplayStyle.None, false);
        });

        [UnityTest]
        public IEnumerator RetryButton_RunsTheRecoveryEndpoint_AndUpdatesTheOverlay() => UniTask.ToCoroutine(async () =>
        {
            this.BuildBoundPanel();
            this.recovery.Ended("lost connection");
            await this.AssertPresentationAfterUpdates("before Retry", "Disconnected: lost connection", DisplayStyle.Flex, DisplayStyle.Flex, true);

            var connectGate = new TaskCompletionSource<bool>();
            this.endpoint.HoldConnect = connectGate.Task;
            try
            {
                Click(this.retry);

                Assert.That(this.endpoint.Connects, Is.EqualTo(1), "Activating the bound Retry button must start a fresh session flow.");
                await this.AssertPresentationAfterUpdates("Retry in flight", "Connection lost. Reconnecting...", DisplayStyle.Flex, DisplayStyle.None, false);
                Assert.That(this.endpoint.UserId, Is.Empty, "The fake connection is still held open.");
            }
            finally
            {
                // Also release a pending retry when an assertion fails.
                connectGate.TrySetResult(true);
            }

            await this.AssertPresentationAfterUpdates("Retry completed", string.Empty, DisplayStyle.None, DisplayStyle.None, false);
            Assert.That(this.endpoint.Connects, Is.EqualTo(1));
            Assert.That(this.endpoint.UserId, Is.EqualTo("user-1"), "Retry must complete the flow through the fake endpoint.");
        });

        [UnityTest]
        public IEnumerator Unbind_ReleasesBindings_AndStopsElementUpdatesAndRetry() =>
            UniTask.ToCoroutine(() => this.AssertReleaseStopsUpdatesAndRetry(destroy: false));

        [UnityTest]
        public IEnumerator DestroySelf_ReleasesBindings_AndStopsElementUpdatesAndRetry() =>
            UniTask.ToCoroutine(() => this.AssertReleaseStopsUpdatesAndRetry(destroy: true));

        private async UniTask AssertReleaseStopsUpdatesAndRetry(bool destroy)
        {
            this.BuildBoundPanel();
            this.recovery.Ended("before release");
            const string frozenCaption = "Disconnected: before release";
            await this.AssertPresentationAfterUpdates("before release", frozenCaption, DisplayStyle.Flex, DisplayStyle.Flex, true);
            var releasedRoot = this.view.Root;
            var bindings = this.view.Bindings;
            Assert.That(bindings.LiveCount, Is.GreaterThan(0), "The live view must have bindings to release.");

            if (destroy) this.view.DestroySelf();
            else this.view.Unbind();

            Assert.That(bindings.IsDisposed, Is.True, "Releasing the view must dispose its bindings.");
            Assert.That(bindings.LiveCount, Is.Zero, "No binding or command subscription may outlive the view.");
            Assert.That(this.view.IsBound, Is.False);
            Assert.That(this.view.Bindings, Is.Null);
            Assert.That(releasedRoot.dataSource, Is.Null);

            if (destroy)
            {
                Assert.That(releasedRoot.panel, Is.Null, "DestroySelf must detach the overlay.");
                // Reattach the retained elements so a leaked binding or button callback has
                // a live panel on which to run; detachment alone must not make this pass.
                this.panelRoot.Add(releasedRoot);
            }
            Assert.That(releasedRoot.panel, Is.Not.Null, "Observe released elements on a live panel.");

            this.recovery.InWorld();
            Assert.That(this.viewModel.Caption, Is.Empty, "Keep the ViewModel alive so all three property changes can expose leaks.");
            Assert.That(this.viewModel.IsVisible, Is.False);
            Assert.That(this.viewModel.CanRetry, Is.False);
            await this.AssertReleasedElementsStayFrozen(releasedRoot, frozenCaption);

            this.recovery.Ended("after release");
            Assert.That(this.viewModel.Caption, Is.EqualTo("Disconnected: after release"));
            Assert.That(this.viewModel.Retry.CanExecute, Is.True, "Retry must be executable so command guards cannot hide a leaked callback.");
            Assert.That(this.retry.enabledInHierarchy, Is.True, "The retained button must still be able to receive submit events.");
            Click(this.retry);
            await this.AssertReleasedElementsStayFrozen(releasedRoot, frozenCaption);
        }

        private async UniTask AssertReleasedElementsStayFrozen(VisualElement releasedRoot, string frozenCaption)
        {
            for (var frame = 0; frame < ReleasedObservationFrames; ++frame)
            {
                await UniTask.NextFrame();
                var context = $"Released view, observation frame {frame + 1}/{ReleasedObservationFrames}.";
                Assert.That(this.caption.text, Is.EqualTo(frozenCaption), context + " Caption must stop following the ViewModel.");
                Assert.That(releasedRoot.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), context + " Root visibility must stop following the ViewModel.");
                Assert.That(this.retry.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), context + " Retry visibility must stop following the ViewModel.");
                Assert.That(this.retry.enabledSelf, Is.True, context + " Command availability must stop changing the released button.");
                Assert.That(this.endpoint.Connects, Is.Zero, context + " A released Retry callback must not reach the recovery endpoint.");
            }

            Assert.That(releasedRoot.TryGetBinding("style.display", out _), Is.False, "Release must remove the root visibility binding.");
            Assert.That(this.caption.TryGetBinding(nameof(TextElement.text), out _), Is.False, "Release must remove the caption binding.");
            Assert.That(this.retry.TryGetBinding("style.display", out _), Is.False, "Release must remove the Retry visibility binding.");
        }

        private sealed class FakeEndpoint : MainSessionFlow.IEndpoint
        {
            public int Connects { get; private set; }

            public Task HoldConnect { get; set; } = Task.CompletedTask;

            public string UserId { get; private set; } = string.Empty;

            public Task<string> AuthenticateDeviceAsync(string deviceId, CancellationToken cancellationToken) =>
                Task.FromResult("user-1");

            public Task<CharacterChoice> SelectCharacterAsync(string userId, CancellationToken cancellationToken) =>
                Task.FromResult(CharacterChoice.Default);

            public Task<string> EnsurePartyAsync(bool create, string partyIdToJoin, CancellationToken cancellationToken) =>
                Task.FromResult(string.Empty);

            public async Task ConnectAsync(string mapId, CancellationToken cancellationToken)
            {
                this.Connects++;
                await this.HoldConnect;
                this.UserId = "user-1";
            }

            public Task ConnectToDungeonAsync(string contentId, string partyId, CancellationToken cancellationToken) =>
                Task.CompletedTask;
        }
    }
}
