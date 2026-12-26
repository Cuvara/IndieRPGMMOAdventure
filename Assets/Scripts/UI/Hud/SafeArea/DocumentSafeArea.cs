namespace Scripts.UI.Hud.SafeArea
{
    using System;
    using System.Runtime.CompilerServices;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>Pads the document while keeping absolute-positioned views inside its content box.</summary>
    public sealed class DocumentSafeArea : IDisposable
    {
        public const long PollIntervalMilliseconds = 250;
        private static readonly ConditionalWeakTable<VisualElement, DocumentSafeArea> Bindings =
            new ConditionalWeakTable<VisualElement, DocumentSafeArea>();

        private readonly VisualElement root;
        private readonly VisualElement content;
        private readonly ISafeAreaSource source;
        private readonly Func<float> pixelsPerPoint;
        private IVisualElementScheduledItem poll;
        private bool listening;
        private bool hasApplied;

        public Vector4 AppliedPadding { get; private set; }

        private DocumentSafeArea(VisualElement root, ISafeAreaSource source, Func<float> pixelsPerPoint)
        {
            this.root = root;
            this.source = source;
            this.pixelsPerPoint = pixelsPerPoint;
            // Padding alone cannot constrain absolute children (StretchToParent). A
            // relative content box gives those children the padded area as their bounds.
            this.content = new VisualElement { name = "safe-area-content", pickingMode = PickingMode.Ignore };
            this.content.style.flexGrow = 1;
            this.content.style.flexShrink = 1;
            this.content.style.minHeight = 0;
            this.root.Add(this.content);
            this.root.RegisterCallback<AttachToPanelEvent>(this.OnAttach);
            this.root.RegisterCallback<DetachFromPanelEvent>(this.OnDetach);
            if (this.root.panel != null) this.Start();
        }

        /// <summary>Call after adding the document's views. Repeated calls reuse the binding.</summary>
        public static DocumentSafeArea Attach(VisualElement root, ISafeAreaSource source = null,
            Func<float> pixelsPerPoint = null)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            var binding = Bindings.GetValue(root, element => new DocumentSafeArea(element,
                source ?? ScreenSafeAreaSource.Instance, pixelsPerPoint));
            for (var i = root.childCount - 1; i >= 0; i--)
            {
                var child = root[i];
                if (child != binding.content) binding.content.Insert(0, child);
            }
            binding.Refresh();
            return binding;
        }

        /// <summary>Returns true only when style values were written.</summary>
        public bool Refresh()
        {
            var padding = this.source.Read().CalculatePadding(
                this.pixelsPerPoint?.Invoke() ?? (this.root.panel?.scaledPixelsPerPoint ?? 0f));
            if (this.hasApplied && padding.Equals(this.AppliedPadding)) return false;
            this.hasApplied = true;
            this.AppliedPadding = padding;
            this.root.style.paddingLeft = padding.x;
            this.root.style.paddingTop = padding.y;
            this.root.style.paddingRight = padding.z;
            this.root.style.paddingBottom = padding.w;
            return true;
        }

        private void OnAttach(AttachToPanelEvent evt)
        {
            if (evt.target == this.root) this.Start();
        }

        private void OnDetach(DetachFromPanelEvent evt)
        {
            if (evt.target == this.root) this.Stop();
        }

        private void OnGeometry(GeometryChangedEvent evt) => this.Refresh();

        private void Start()
        {
            if (this.listening) return;
            this.listening = true;
            this.root.RegisterCallback<GeometryChangedEvent>(this.OnGeometry);
            this.poll ??= this.root.schedule.Execute(() => this.Refresh()).Every(PollIntervalMilliseconds);
            this.poll.Resume();
            this.Refresh();
        }

        private void Stop()
        {
            this.poll?.Pause();
            this.root.UnregisterCallback<GeometryChangedEvent>(this.OnGeometry);
            this.listening = false;
        }

        public void Dispose()
        {
            this.Stop();
            this.root.UnregisterCallback<AttachToPanelEvent>(this.OnAttach);
            this.root.UnregisterCallback<DetachFromPanelEvent>(this.OnDetach);
            Bindings.Remove(this.root);
        }
    }
}
