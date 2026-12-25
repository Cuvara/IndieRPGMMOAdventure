namespace Scripts.UI.Session
{
    using Cuvara.UIToolkit.Utilities;
    using Cuvara.UIToolkit.View;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// The session-status overlay: a full-screen dim layer with the cause and a Retry button,
    /// shown while the session is reconnecting or has ended (audit CN-02). Binds to
    /// <see cref="SessionStatusViewModel"/>; the only layer here that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Built in code rather than from UXML: it is one label and one button with no designer
    /// iteration ahead of it, and a code-built tree needs no generated <c>.uxml.g.cs</c>. It
    /// borrows the gameplay panel's <see cref="PanelSettings"/> and sits above it by sort
    /// order. There is no Back-to-login button; add one beside Retry when there is somewhere
    /// to go back to.
    /// </para>
    /// <para>
    /// MVVM (<c>Documentation~/MVVM.md</c>): the host calls <see cref="BaseBindableView{TViewModel}.Bind"/>
    /// once. The dim layer follows <c>IsVisible</c>, the caption follows <c>Caption</c>, and the
    /// button is shown while <c>CanRetry</c> and runs <c>Retry</c> (the command also keeps it
    /// enabled exactly while it can run). <see cref="BaseBindableView{TViewModel}.Unbind"/>
    /// (also run by <c>DestroySelf</c>) releases every binding.
    /// </para>
    /// </remarks>
    public sealed class SessionStatusView : BaseBindableView<SessionStatusViewModel>
    {
        /// <summary>Above the gameplay panel (sort order 0) and the HUD.</summary>
        public const float SortingOrder = 1000f;

        public const string RootName = "session-status";
        public const string CaptionName = "session-status-caption";
        public const string RetryName = "session-status-retry";

        private readonly Label caption;
        private readonly Button retry;
        private readonly GameObject host;

        /// <summary>Builds the tree; <paramref name="host"/> is destroyed with the view, or null when the caller owns the parent.</summary>
        public SessionStatusView(GameObject host = null)
            : base(BuildRoot())
        {
            this.host = host;
            this.StretchToParent();
            this.caption = this.Root.Require<Label>(CaptionName);
            this.retry = this.Root.Require<Button>(RetryName);
        }

        /// <summary>
        /// Creates the overlay in a <see cref="UIDocument"/> of its own, bound to nothing yet, or
        /// returns null when the panel settings are not in Resources (a headless or test run): the
        /// session then runs without the player-facing UI.
        /// </summary>
        /// <param name="panelSettingsResource">Resources path of the <see cref="PanelSettings"/> to borrow.</param>
        public static SessionStatusView TryCreate(string panelSettingsResource)
        {
            var settings = Resources.Load<PanelSettings>(panelSettingsResource);
            if (settings == null) return null;

            // Inactive while wiring, so the document attaches to its panel exactly once.
            var host = new GameObject("SessionStatus");
            host.SetActive(false);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            document.sortingOrder = SortingOrder;
            host.SetActive(true);

            var view = new SessionStatusView(host);
            document.rootVisualElement.Add(view.Root);

            // BaseUIToolkitView starts transparent and click-through; the dim layer is
            // display:none until a status is visible, so showing the root costs nothing.
            view.Show();
            return view;
        }

        protected override void OnBind(SessionStatusViewModel viewModel, ViewBindings bindings)
        {
            bindings.Visible(this.Root, nameof(SessionStatusViewModel.IsVisible));
            bindings.Text(this.caption, nameof(SessionStatusViewModel.Caption));
            bindings.Visible(this.retry, nameof(SessionStatusViewModel.CanRetry));
            bindings.Command(this.retry, viewModel.Retry);
        }

        protected override void OnDestroyView()
        {
            if (this.host != null) UnityEngine.Object.Destroy(this.host);
        }

        private static VisualElement BuildRoot()
        {
            var root = new VisualElement { name = RootName };
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            root.style.display = DisplayStyle.None;

            var caption = new Label { name = CaptionName };
            caption.style.color = Color.white;
            caption.style.fontSize = 24;
            caption.style.whiteSpace = WhiteSpace.Normal;
            caption.style.maxWidth = 640;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(caption);

            var retry = new Button { name = RetryName, text = "Retry" };
            retry.style.marginTop = 16;
            retry.style.paddingLeft = 32;
            retry.style.paddingRight = 32;
            root.Add(retry);

            return root;
        }
    }
}
