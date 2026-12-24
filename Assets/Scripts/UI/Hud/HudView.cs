namespace Scripts.UI.Hud
{
    using Cuvara.UIToolkit.View;
    using UnityEngine.UIElements;

    /// <summary>
    /// The gameplay HUD view: binds the UXML to <see cref="HudViewModel"/> with runtime data
    /// binding, once, in <see cref="OnBind"/>. The ONLY layer that knows UI Toolkit exists.
    /// </summary>
    /// <remarks>
    /// <para>The other half of this <c>partial</c> is <c>Generated/HudView.uxml.g.cs</c>:
    /// one typed property per named element in <c>HudView.uxml</c>, resolved through
    /// <c>Require&lt;T&gt;</c> by <c>AssignQueries</c> — a UXML rename fails loudly at
    /// construction, before any binding is created. The UXML is enrolled in the codegen
    /// (the generated file's existence is the enrollment), so saving it regenerates the
    /// bindings and CI's drift check keeps the pair honest.</para>
    ///
    /// <para>MVVM (com.cuvara.uitoolkit 0.12, <c>Documentation~/MVVM.md</c>): the host calls
    /// <see cref="BaseBindableView{TViewModel}.Bind"/> once; after that a property write on
    /// the ViewModel reaches the elements through the binding system, on notification, with
    /// no call into this class. All bindings are ToTarget — this HUD has no inputs and no
    /// commands. <see cref="BaseBindableView{TViewModel}.Unbind"/> (also run by
    /// <c>DestroySelf</c>) releases every binding.</para>
    ///
    /// <para>The UI-type conversions live here, as converters on the bindings: the
    /// ViewModel exposes a plain 0..1 float and plain ints; <c>StyleLength</c> and the
    /// "Players N" label format never leak above the View.</para>
    /// </remarks>
    public sealed partial class HudView : BaseBindableView<HudViewModel>
    {
        public HudView(VisualTreeAsset visualTreeAsset) : base(visualTreeAsset)
        {
            this.StretchToParent();
            this.AssignQueries(this.Root);
        }

        protected override void OnBind(HudViewModel viewModel, ViewBindings bindings)
        {
            bindings.Text(this.HudHealthCaption, nameof(HudViewModel.HealthCaption));
            bindings.Text(this.HudPosition, nameof(HudViewModel.PositionCaption));
            bindings.OneWay<float, StyleLength>(this.HudHealthFill, "style.width", nameof(HudViewModel.HealthFraction),
                fraction => new StyleLength(Length.Percent(fraction * 100f)));
            bindings.OneWay<int, string>(this.HudPlayers, nameof(Label.text), nameof(HudViewModel.PlayersVisible),
                count => $"Players {count}");
            bindings.OneWay<int, string>(this.HudEntities, nameof(Label.text), nameof(HudViewModel.EntitiesVisible),
                count => $"Entities {count}");
        }
    }
}
