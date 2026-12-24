namespace Tests.Editor.Account
{
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Account;

    /// <summary><see cref="AccountEntryViewModel"/>: the open function and the session-driven visibility.</summary>
    public sealed class AccountEntryViewModelTests
    {
        [Test]
        public void Open_InvokesTheOpenFunction_OncePerClick()
        {
            var opens = 0;
            var entry = new AccountEntryViewModel(() =>
            {
                ++opens;
                return UniTask.CompletedTask;
            });

            Assert.That(entry.Open.CanExecute, Is.True);
            entry.Open.Execute();
            Assert.That(opens, Is.EqualTo(1));
            entry.Open.Execute();
            Assert.That(opens, Is.EqualTo(2));
        }

        [Test]
        public void Refresh_TogglesVisible_AndStartsHidden()
        {
            var entry = new AccountEntryViewModel(() => UniTask.CompletedTask);
            var changes = 0;
            entry.propertyChanged += (_, args) =>
            {
                if (args.propertyName.ToString() == nameof(AccountEntryViewModel.Visible)) ++changes;
            };

            Assert.That(entry.Visible, Is.False);
            entry.Refresh(true);
            Assert.That(entry.Visible, Is.True);
            entry.Refresh(true);
            Assert.That(changes, Is.EqualTo(1), "an unchanged value notifies nothing");
            entry.Refresh(false);
            Assert.That(entry.Visible, Is.False);
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void Ctor_RejectsANullOpenFunction()
        {
            Assert.That(() => new AccountEntryViewModel(null), Throws.ArgumentNullException);
        }
    }
}
