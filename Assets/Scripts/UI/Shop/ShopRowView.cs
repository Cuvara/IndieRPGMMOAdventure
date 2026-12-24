namespace Scripts.UI.Shop
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Collections;
    using Cuvara.UIToolkit.View;
    using Cuvara.UIToolkit.ViewModel;
    using Scripts.Gameplay.Economy.AssetCache;
    using UnityEngine.UIElements;

    /// <summary>
    /// One shop row: the name, the cost and give amounts with their icons, and a Buy or Sell
    /// button that runs the ViewModel's command with the row's id.
    /// </summary>
    /// <remarks>
    /// Built once per visible list slot and re-pointed at a row on bind. A <see cref="ShopRow"/>
    /// is an immutable snapshot (the ViewModel replaces rows), so the amounts are built when a
    /// row is bound. Each icon listens to its <see cref="AssetCacheEntry"/> until the row is
    /// unbound or disposed, so a late icon download still lands and nothing leaks.
    /// </remarks>
    public sealed class ShopRowView : BaseBindableItemView<ShopRow>
    {
        private readonly UICommand<string> command;
        private readonly Label name;
        private readonly VisualElement amounts;
        private readonly Button button;

        public ShopRowView(string action, UICommand<string> command) : base(new VisualElement())
        {
            this.command = command ?? throw new ArgumentNullException(nameof(command));
            this.Root.AddToClassList("shop-row");
            this.name = new Label { name = "name" };
            this.amounts = new VisualElement { name = "amounts" };
            this.button = new Button { text = action };
            this.Root.Add(this.name);
            this.Root.Add(this.amounts);
            this.Root.Add(this.button);
        }

        protected override void OnBind(ViewBindings bindings)
        {
            bindings.Command(this.button, this.command, () => this.Item?.Id);

            // Disposing the row view (list rebuild or screen unbind) releases the icon listeners.
            bindings.Add(new ShopSubscription(this.ClearAmounts));
        }

        protected override void OnItemBound(ShopRow row)
        {
            this.name.text = row?.Name ?? string.Empty;
            this.ClearAmounts();
            if (row == null) return;

            this.AddAmounts("Cost", row.Cost);
            this.AddAmounts("Give", row.Give);
        }

        protected override void OnItemUnbound(ShopRow row)
        {
            this.ClearAmounts();
        }

        private void AddAmounts(string caption, IReadOnlyList<ShopAmount> values)
        {
            if (values == null || values.Count == 0) return;

            this.amounts.Add(new Label(caption + ":"));
            foreach (var amount in values)
            {
                var line = new VisualElement();
                line.AddToClassList("shop-amount");
                var image = new Image();
                image.AddToClassList("shop-icon");

                if (amount.Icon != null)
                {
                    var entry = amount.Icon;
                    image.image = entry.Texture;
                    Action<AssetCacheEntry> update = current => image.image = current.Texture;
                    entry.Updated += update;
                    line.userData = new ShopSubscription(() => entry.Updated -= update);
                }

                line.Add(image);
                line.Add(new Label(amount.Amount + " " + amount.Name));
                this.amounts.Add(line);
            }
        }

        private void ClearAmounts()
        {
            foreach (var child in this.amounts.Children()) (child.userData as IDisposable)?.Dispose();
            this.amounts.Clear();
        }
    }
}
