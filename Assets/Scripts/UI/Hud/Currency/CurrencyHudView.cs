namespace Scripts.UI.Hud.Currency
{
    using System;
    using System.Globalization;
    using Cuvara.UIToolkit.View;
    using Cuvara.UIToolkit.ViewModel;
    using Scripts.Gameplay.Economy.AssetCache;
    using UnityEngine.UIElements;

    /// <summary>
    /// The currency HUD view: shows <see cref="CurrencyHudViewModel.Rows"/> as one
    /// <c>currency-&lt;id&gt;</c> row each inside a <c>currency-hud</c> container it adds to the
    /// supplied host. The ONLY layer here that knows UI Toolkit.
    /// </summary>
    /// <remarks>
    /// <para>MVVM (com.cuvara.uitoolkit, <c>Documentation~/MVVM.md</c>), a view outside the
    /// navigator: the host calls <see cref="BaseBindableView{TViewModel}.Bind"/> once and
    /// <see cref="BaseBindableView{TViewModel}.Unbind"/> (also run by <see cref="Dispose"/>)
    /// releases everything. Dispose also removes the container from the host.</para>
    /// <para>The rows are a handful of elements, not a scrolling collection, so they are plain
    /// children and not a virtualized <c>ListView</c>. Each row's balance is a
    /// <see cref="ViewBindings.Observe"/> on the row ViewModel: it applies at once and on every
    /// notification, whether or not the element is in a panel yet. The icon listens to its
    /// <see cref="AssetCacheEntry"/> until the rows are rebuilt or the view unbinds, so a late
    /// download lands and nothing leaks.</para>
    /// </remarks>
    public sealed class CurrencyHudView : BaseBindableView<CurrencyHudViewModel>, IDisposable
    {
        private const float IconSize = 24f;

        public CurrencyHudView(VisualElement host) : base(new VisualElement { name = "currency-hud" })
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            host.Add(this.Root);

            // The base starts a view transparent and click-through; this one is shown as soon as it is hosted.
            this.Show();
        }

        public void Dispose() => this.DestroySelf();

        protected override void OnBind(CurrencyHudViewModel viewModel, ViewBindings bindings)
        {
            bindings.Add(new RowSet(this.Root, viewModel.Rows));
        }

        /// <summary>Builds the row elements for a list and tears them down on rebuild or release.</summary>
        private sealed class RowSet : IDisposable
        {
            private readonly VisualElement container;
            private readonly BindableList<CurrencyRowViewModel> rows;
            private ViewBindings rowBindings;
            private bool disposed;

            public RowSet(VisualElement container, BindableList<CurrencyRowViewModel> rows)
            {
                this.container = container;
                this.rows = rows;
                rows.Changed += this.OnRowsChanged;
                this.Rebuild();
            }

            public void Dispose()
            {
                if (this.disposed) return;
                this.disposed = true;
                this.rows.Changed -= this.OnRowsChanged;
                this.Clear();
            }

            private void OnRowsChanged(BindableListChange change) => this.Rebuild();

            private void Rebuild()
            {
                this.Clear();
                this.rowBindings = new ViewBindings();
                foreach (var row in this.rows) this.container.Add(this.CreateRow(row));
            }

            private void Clear()
            {
                this.rowBindings?.Dispose();
                this.rowBindings = null;
                this.container.Clear();
            }

            private VisualElement CreateRow(CurrencyRowViewModel row)
            {
                var element = new VisualElement { name = "currency-" + row.Id };
                element.style.flexDirection = FlexDirection.Row;

                var image = new Image { name = "icon" };
                image.style.width = IconSize;
                image.style.height = IconSize;
                var icon = row.Icon;
                if (icon != null)
                {
                    image.image = icon.Texture;
                    Action<AssetCacheEntry> update = entry => image.image = entry.Texture;
                    icon.Updated += update;
                    this.rowBindings.Add(new Release(() => icon.Updated -= update));
                }

                element.Add(image);
                element.Add(new Label(row.Name) { name = "name" });

                var amount = new Label { name = "balance" };
                this.rowBindings.Observe(row, nameof(CurrencyRowViewModel.Balance),
                    () => amount.text = row.Balance.ToString(CultureInfo.InvariantCulture));
                element.Add(amount);
                return element;
            }
        }

        private sealed class Release : IDisposable
        {
            private Action release;

            public Release(Action release) => this.release = release;

            public void Dispose()
            {
                var action = this.release;
                this.release = null;
                action?.Invoke();
            }
        }
    }
}
