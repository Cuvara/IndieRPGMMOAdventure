namespace Scripts.UI.Account
{
    using System;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Unity.Properties;

    /// <summary>
    /// The in-world "Secure account" entry's ViewModel: one button that opens the
    /// "Secure your account" popup, shown only while a session exists.
    /// </summary>
    /// <remarks>
    /// Not a navigator screen: the DI host loads <see cref="AccountEntryView"/> itself, binds it
    /// with <c>Bind</c>, and supplies <c>open</c> as
    /// <c>() =&gt; navigator.PushAsync&lt;SecureAccountViewModel&gt;()</c>. It starts hidden; the host
    /// calls <see cref="Refresh"/> when the session state changes.
    /// </remarks>
    public sealed class AccountEntryViewModel : BindableViewModel
    {
        private readonly Func<UniTask> open;
        private bool visible;

        /// <param name="open">Opens the popup. Called once per click.</param>
        public AccountEntryViewModel(Func<UniTask> open)
        {
            this.open = open ?? throw new ArgumentNullException(nameof(open));
            this.Open = new UICommand(() => this.open().Forget());
        }

        /// <summary>True while the entry is shown.</summary>
        [CreateProperty]
        public bool Visible
        {
            get => this.visible;
            private set => this.Set(ref this.visible, value);
        }

        /// <summary>Opens the "Secure your account" popup.</summary>
        public UICommand Open { get; }

        /// <summary>Shows the entry while <paramref name="hasSession"/> is true, hides it otherwise.</summary>
        public void Refresh(bool hasSession)
        {
            this.Visible = hasSession;
        }
    }
}
