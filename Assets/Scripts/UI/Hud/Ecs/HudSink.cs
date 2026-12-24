namespace Scripts.UI.Hud.Ecs
{
    using System;
    using Cuvara.UIToolkit.Ecs;
    using Scripts.UI.Hud;

    /// <summary>
    /// The sink: receives boundary <see cref="HudSnapshot"/>s from the bridge and writes
    /// them onto the bindable <see cref="HudViewModel"/>.
    /// </summary>
    /// <remarks>
    /// <para>It implements <see cref="IViewModelSink{TViewModel}"/> — the bridge knows it as
    /// "a sink". It is a separate adapter rather than the ViewModel itself because
    /// <see cref="HudSnapshot"/> lives in this ECS-gated assembly while
    /// <see cref="HudViewModel"/> stays in <c>NDC.Scripts.UI</c>, which compiles without
    /// Entities.</para>
    /// <para>It references no <c>UIDocument</c>, <c>VisualElement</c>, <c>DataBinding</c>,
    /// UXML or USS, and no view: the view binds to the same ViewModel on its own
    /// (<c>HudView.Bind</c>). The <c>Set</c> guard in <c>BindableViewModel</c> means an
    /// identical push (the bridge's catch-up pass, say) raises nothing and costs the UI
    /// nothing.</para>
    /// </remarks>
    public sealed class HudSink : IViewModelSink<HudSnapshot>
    {
        public HudSink(HudViewModel viewModel)
        {
            this.ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        }

        /// <summary>The ViewModel this sink writes.</summary>
        public HudViewModel ViewModel { get; }

        public void Push(in HudSnapshot snapshot)
        {
            this.ViewModel.HealthCaption = snapshot.HealthCaption;
            this.ViewModel.HealthFraction = snapshot.HealthFraction;
            this.ViewModel.PositionCaption = snapshot.PositionCaption;
            this.ViewModel.PlayersVisible = snapshot.PlayersVisible;
            this.ViewModel.EntitiesVisible = snapshot.EntitiesVisible;
        }
    }
}
