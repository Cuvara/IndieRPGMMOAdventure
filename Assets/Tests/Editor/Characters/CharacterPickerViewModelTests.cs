namespace Tests.Editor.Characters
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Characters;

    /// <summary>
    /// <see cref="CharacterPickerViewModel"/> against a fake <see cref="ICharacterRosterService"/>
    /// whose requests stay pending until the test settles them, and the
    /// <see cref="CharacterPickerGate"/> it completes.
    /// </summary>
    /// <remarks>
    /// The roster loads through <see cref="CharacterPickerViewModel.LoadAsync"/> and the commands
    /// run through <c>ExecuteAsync</c> with a test-owned token that stands for the screen's
    /// lifetime; <see cref="CharacterPickerViewModel.PopScreen"/> and
    /// <see cref="CharacterPickerViewModel.Confirm"/> are replaced, so no navigator and no
    /// dialog are needed. The synchronization context is cleared so the fake's completions resume
    /// the ViewModel inline, on the test thread.
    /// </remarks>
    public sealed class CharacterPickerViewModelTests
    {
        private static readonly CharacterRosterEntry Alpha = new CharacterRosterEntry("id-a", "Alpha", 0);
        private static readonly CharacterRosterEntry Bravo = new CharacterRosterEntry("id-b", "Bravo", 1);
        private static readonly CharacterRosterEntry Charlie = new CharacterRosterEntry("id-c", "Charlie", 3);

        private SynchronizationContext saved;
        private FakeCharacterRosterService service;
        private CharacterPickerGate gate;
        private CharacterPickerViewModel viewModel;
        private CancellationTokenSource lifetime;
        private List<string> questions;
        private bool confirmAnswer;
        private int pops;

        [SetUp]
        public void SetUp()
        {
            this.saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new FakeCharacterRosterService();
            this.gate = new CharacterPickerGate();
            this.lifetime = new CancellationTokenSource();
            this.questions = new List<string>();
            this.confirmAnswer = true;
            this.pops = 0;
            this.viewModel = new CharacterPickerViewModel(this.service, this.gate);
            this.viewModel.PopScreen = () =>
            {
                ++this.pops;
                return UniTask.CompletedTask;
            };
            this.viewModel.Confirm = question =>
            {
                this.questions.Add(question);
                return UniTask.FromResult(this.confirmAnswer);
            };
        }

        [TearDown]
        public void TearDown()
        {
            this.lifetime.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.saved);
        }

        private void Load(int maxSlots, params CharacterRosterEntry[] characters)
        {
            var run = this.viewModel.LoadAsync(this.lifetime.Token);
            Assert.That(this.viewModel.Busy, Is.True, "busy while the roster loads");
            this.service.List.SetResult(FakeCharacterRosterService.Roster(maxSlots, characters));
            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Busy, Is.False);
        }

        private string[] Names()
        {
            return this.viewModel.Characters.Select(row => row.Name).ToArray();
        }

        private static CharacterPickResult ResultOf(CharacterPickerGate gate)
        {
            var wait = gate.WaitAsync(CancellationToken.None);
            Assert.That(wait.IsCompleted, Is.True, "the gate was completed");
            return wait.Result;
        }

        // ---- Load ----

        [Test]
        public void EmptyRoster_ShowsTheCreateFormDirectly()
        {
            Assert.That(this.viewModel.ShowCreateForm, Is.False, "nothing shows before the roster loads");
            Assert.That(this.viewModel.Create.CanExecute, Is.False);

            this.Load(4);

            Assert.That(this.viewModel.Loaded, Is.True);
            Assert.That(this.viewModel.Empty, Is.True);
            Assert.That(this.viewModel.ShowCreateForm, Is.True);
            Assert.That(this.viewModel.ShowList, Is.False);
            Assert.That(this.viewModel.Create.CanExecute, Is.True);
            Assert.That(this.viewModel.CanEditName, Is.True);
            Assert.That(this.viewModel.CancelCreate.CanExecute, Is.False, "there is no list to go back to");
            Assert.That(this.viewModel.Play.CanExecute, Is.False);
            Assert.That(this.viewModel.HasSelection, Is.False);
            Assert.That(this.viewModel.SlotsText, Is.EqualTo("0 / 4 characters"));
        }

        [Test]
        public void Roster_IsListedInSlotOrder_AndTheFirstIsSelected()
        {
            this.Load(4, Charlie, Alpha, Bravo);

            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha", "Bravo", "Charlie" }));
            Assert.That(this.viewModel.Empty, Is.False);
            Assert.That(this.viewModel.ShowList, Is.True);
            Assert.That(this.viewModel.ShowCreateForm, Is.False);
            Assert.That(this.viewModel.SelectedIndex, Is.EqualTo(0));
            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-a"));
            Assert.That(this.viewModel.Characters[0].Selected, Is.True);
            Assert.That(this.viewModel.Characters[0].SlotText, Is.EqualTo("Slot 1"));
            Assert.That(this.viewModel.Play.CanExecute, Is.True);
            Assert.That(this.viewModel.SlotsText, Is.EqualTo("3 / 4 characters"));
        }

        [Test]
        public void ListFailure_SetsTheError_AndRetryLoadsAgain()
        {
            var run = this.viewModel.LoadAsync(this.lifetime.Token);
            this.service.List.SetException(new InvalidOperationException("Roster unavailable."));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded), "a failed load never throws");
            Assert.That(this.viewModel.Error, Is.EqualTo("Roster unavailable."));
            Assert.That(this.viewModel.LoadFailed, Is.True);
            Assert.That(this.viewModel.Loaded, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Retry.CanExecute, Is.True);
            Assert.That(this.viewModel.Create.CanExecute, Is.False, "nothing can be created over an unknown roster");
            Assert.That(this.viewModel.ShowCreateForm, Is.False);

            this.service.ResetList();
            var retry = this.viewModel.Retry.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.ListCalls, Is.EqualTo(2));
            Assert.That(this.viewModel.Error, Is.Empty, "a retry clears the old error");
            Assert.That(this.viewModel.LoadFailed, Is.False);
            this.service.List.SetResult(FakeCharacterRosterService.Roster(4, Bravo));

            Assert.That(retry.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Loaded, Is.True);
            Assert.That(this.viewModel.Retry.CanExecute, Is.False);
            Assert.That(this.Names(), Is.EqualTo(new[] { "Bravo" }));
        }

        [Test]
        public void ListFailure_UsesTheSuppliedDescription()
        {
            var described = new CharacterPickerViewModel(this.service, this.gate, exception => "described: " + exception.Message);
            _ = described.LoadAsync(this.lifetime.Token);
            this.service.List.SetException(new InvalidOperationException("boom"));

            Assert.That(described.Error, Is.EqualTo("described: boom"));
        }

        [Test]
        public void ClosingTheScreenMidLoad_SetsNoError()
        {
            var run = this.viewModel.LoadAsync(this.lifetime.Token);
            this.lifetime.Cancel();

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.LoadFailed, Is.False);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        // ---- Select and Play ----

        [Test]
        public void SelectThenPlay_CompletesTheGateWithThatCharacter_ThenPops()
        {
            this.Load(4, Alpha, Bravo);

            this.viewModel.Select.Execute("id-b");

            Assert.That(this.viewModel.SelectedIndex, Is.EqualTo(1));
            Assert.That(this.viewModel.Characters[0].Selected, Is.False);
            Assert.That(this.viewModel.Characters[1].Selected, Is.True);
            Assert.That(this.gate.IsCompleted, Is.False);

            this.viewModel.Play.Execute();

            var result = ResultOf(this.gate);
            Assert.That(result.Id, Is.EqualTo("id-b"));
            Assert.That(result.Name, Is.EqualTo("Bravo"));
            Assert.That(result.Created, Is.False);
            Assert.That(this.pops, Is.EqualTo(1));
            Assert.That(this.viewModel.Busy, Is.True, "the screen is closing; no second choice");
            Assert.That(this.viewModel.Play.CanExecute, Is.False);
        }

        [Test]
        public void SelectingAnUnknownId_KeepsTheSelection()
        {
            this.Load(4, Alpha, Bravo);

            this.viewModel.Select.Execute("missing");

            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-a"));
        }

        // ---- Create ----

        [Test]
        public void Create_Success_AddsAndSelectsTheNewCharacter_AndPlayReportsCreated()
        {
            this.Load(4, Alpha, Charlie);
            this.viewModel.NewCharacter.Execute();
            Assert.That(this.viewModel.ShowCreateForm, Is.True);
            this.viewModel.NewName = "  Delta ";

            var run = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.CreatedNames, Is.EqualTo(new[] { "Delta" }), "the trimmed name is sent");
            Assert.That(this.viewModel.Busy, Is.True);

            this.service.Create.SetResult(new CharacterRosterEntry("id-d", "Delta", 1));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha", "Delta", "Charlie" }), "inserted in slot order");
            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-d"));
            Assert.That(this.viewModel.SelectedIndex, Is.EqualTo(1));
            Assert.That(this.viewModel.ShowCreateForm, Is.False);
            Assert.That(this.viewModel.NewName, Is.Empty);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.gate.IsCompleted, Is.False, "creating does not play");

            this.viewModel.Play.Execute();
            var result = ResultOf(this.gate);
            Assert.That(result.Id, Is.EqualTo("id-d"));
            Assert.That(result.Created, Is.True);
        }

        [Test]
        public void Create_OnAnEmptyRoster_ShowsTheListWithTheNewCharacter()
        {
            this.Load(4);
            this.viewModel.NewName = "Echo";

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            this.service.Create.SetResult(new CharacterRosterEntry("id-e", "Echo", 0));

            Assert.That(this.viewModel.Empty, Is.False);
            Assert.That(this.viewModel.ShowList, Is.True);
            Assert.That(this.viewModel.ShowCreateForm, Is.False);
            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-e"));
            Assert.That(this.viewModel.Play.CanExecute, Is.True);
        }

        [Test]
        public void Create_Failure_ShowsTheServerText_AndLeavesTheGateOpen()
        {
            this.Load(4, Alpha);
            this.viewModel.NewCharacter.Execute();
            this.viewModel.NewName = "Ab";

            var run = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            this.service.Create.SetException(new InvalidOperationException("invalid character name"));

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.viewModel.Error, Is.EqualTo("invalid character name"));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha" }));
            Assert.That(this.viewModel.ShowCreateForm, Is.True, "the form stays open to fix the name");
            Assert.That(this.viewModel.NewName, Is.EqualTo("Ab"));
            Assert.That(this.viewModel.Create.CanExecute, Is.True);
            Assert.That(this.pops, Is.Zero);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("ABCDEFGHIJKLMNOPQ")]
        public void Create_InvalidName_NeverCallsTheService(string name)
        {
            this.Load(4);
            this.viewModel.NewName = name;

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);

            Assert.That(this.service.CreateCalls, Is.Zero);
            Assert.That(this.viewModel.Error, Is.EqualTo(CharacterNameRules.Validate(name)));
            Assert.That(this.viewModel.Error, Is.Not.Empty);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Create_ClosingTheScreenMidRequest_SetsNoError_AndAddsNothing()
        {
            this.Load(4);
            this.viewModel.NewName = "Foxtrot";

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            this.lifetime.Cancel();

            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.viewModel.Characters.Count, Is.Zero);
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void FullRoster_DisablesCreate()
        {
            this.Load(2, Alpha, Bravo);

            Assert.That(this.viewModel.Full, Is.True);
            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            Assert.That(this.viewModel.NewCharacter.CanExecute, Is.False);
            Assert.That(this.viewModel.CanEditName, Is.False);
            Assert.That(this.viewModel.ShowCreateForm, Is.False);
            Assert.That(this.viewModel.SlotsText, Is.EqualTo("2 / 2 characters"));

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.service.CreateCalls, Is.Zero);
        }

        [Test]
        public void CreatingTheLastFreeSlot_DisablesCreate()
        {
            this.Load(2, Alpha);
            this.viewModel.NewCharacter.Execute();
            this.viewModel.NewName = "Golf";

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);
            this.service.Create.SetResult(new CharacterRosterEntry("id-g", "Golf", 1));

            Assert.That(this.viewModel.Full, Is.True);
            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            Assert.That(this.viewModel.NewCharacter.CanExecute, Is.False);
        }

        [Test]
        public void UnknownCap_NeverDisablesCreate()
        {
            this.Load(0, Alpha, Bravo, Charlie);

            Assert.That(this.viewModel.Full, Is.False);
            Assert.That(this.viewModel.NewCharacter.CanExecute, Is.True);
            Assert.That(this.viewModel.SlotsText, Is.EqualTo("3 characters"));
        }

        [Test]
        public void CancelCreate_ReturnsToTheList()
        {
            this.Load(4, Alpha);
            this.viewModel.NewCharacter.Execute();
            this.viewModel.NewName = "Hotel";

            this.viewModel.CancelCreate.Execute();

            Assert.That(this.viewModel.ShowCreateForm, Is.False);
            Assert.That(this.viewModel.ShowList, Is.True);
            Assert.That(this.viewModel.NewName, Is.Empty);
        }

        // ---- Delete ----

        [Test]
        public void Delete_Confirmed_RemovesTheCharacter_AndSelectsTheNext()
        {
            this.Load(4, Alpha, Bravo, Charlie);
            this.viewModel.Select.Execute("id-b");

            var run = this.viewModel.Delete.ExecuteAsync(this.lifetime.Token);
            Assert.That(this.questions, Is.EqualTo(new[] { CharacterPickerViewModel.DeleteQuestion("Bravo") }));
            Assert.That(this.service.DeletedIds, Is.EqualTo(new[] { "id-b" }));
            Assert.That(this.viewModel.Busy, Is.True);

            this.service.Delete.SetResult(true);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha", "Charlie" }));
            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-c"));
            Assert.That(this.viewModel.Busy, Is.False);
            Assert.That(this.viewModel.Error, Is.Empty);
            Assert.That(this.gate.IsCompleted, Is.False);
        }

        [Test]
        public void Delete_Declined_SendsNothing()
        {
            this.Load(4, Alpha, Bravo);
            this.confirmAnswer = false;

            var run = this.viewModel.Delete.ExecuteAsync(this.lifetime.Token);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(this.questions.Count, Is.EqualTo(1));
            Assert.That(this.service.DeleteCalls, Is.Zero);
            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha", "Bravo" }));
            Assert.That(this.viewModel.Selected.Id, Is.EqualTo("id-a"));
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void Delete_WithNoViewBound_IsDeclinedByDefault()
        {
            var unbound = new CharacterPickerViewModel(this.service, this.gate);
            _ = unbound.LoadAsync(this.lifetime.Token);
            this.service.List.SetResult(FakeCharacterRosterService.Roster(4, Alpha));

            _ = unbound.Delete.ExecuteAsync(this.lifetime.Token);

            Assert.That(this.service.DeleteCalls, Is.Zero);
            Assert.That(unbound.Characters.Count, Is.EqualTo(1));
        }

        [Test]
        public void Delete_TheLastCharacter_ShowsTheCreateForm()
        {
            this.Load(4, Alpha);

            _ = this.viewModel.Delete.ExecuteAsync(this.lifetime.Token);
            this.service.Delete.SetResult(true);

            Assert.That(this.viewModel.Empty, Is.True);
            Assert.That(this.viewModel.ShowCreateForm, Is.True);
            Assert.That(this.viewModel.HasSelection, Is.False);
            Assert.That(this.viewModel.Play.CanExecute, Is.False);
            Assert.That(this.viewModel.Delete.CanExecute, Is.False);
        }

        [Test]
        public void Delete_Failure_ShowsTheError_AndKeepsTheCharacter()
        {
            this.Load(4, Alpha);

            _ = this.viewModel.Delete.ExecuteAsync(this.lifetime.Token);
            this.service.Delete.SetException(new InvalidOperationException("rate limited"));

            Assert.That(this.viewModel.Error, Is.EqualTo("rate limited"));
            Assert.That(this.Names(), Is.EqualTo(new[] { "Alpha" }));
            Assert.That(this.viewModel.Busy, Is.False);
        }

        [Test]
        public void DeletingAFullRoster_EnablesCreateAgain()
        {
            this.Load(2, Alpha, Bravo);
            Assert.That(this.viewModel.Create.CanExecute, Is.False);

            _ = this.viewModel.Delete.ExecuteAsync(this.lifetime.Token);
            this.service.Delete.SetResult(true);

            Assert.That(this.viewModel.Full, Is.False);
            Assert.That(this.viewModel.Create.CanExecute, Is.True);
            Assert.That(this.viewModel.NewCharacter.CanExecute, Is.True);
        }

        // ---- Busy ----

        [Test]
        public void Busy_DisablesEveryCommand()
        {
            this.Load(4, Alpha);
            this.viewModel.NewCharacter.Execute();
            this.viewModel.NewName = "India";

            _ = this.viewModel.Create.ExecuteAsync(this.lifetime.Token);

            Assert.That(this.viewModel.Busy, Is.True);
            Assert.That(this.viewModel.Idle, Is.False);
            Assert.That(this.viewModel.Play.CanExecute, Is.False);
            Assert.That(this.viewModel.Delete.CanExecute, Is.False);
            Assert.That(this.viewModel.Create.CanExecute, Is.False);
            Assert.That(this.viewModel.Select.CanExecute, Is.False);
            Assert.That(this.viewModel.CancelCreate.CanExecute, Is.False);
            Assert.That(this.viewModel.CanEditName, Is.False);

            this.viewModel.Play.Execute();
            Assert.That(this.gate.IsCompleted, Is.False);
        }

        // ---- Gate ----

        [Test]
        public void Gate_FirstResultStands_AndResetStartsAFreshWaitOnlyAfterCompletion()
        {
            var pending = this.gate.WaitAsync(CancellationToken.None);
            this.gate.Reset();
            Assert.That(this.gate.TryComplete(new CharacterPickResult("one", "One", false)), Is.True);
            Assert.That(this.gate.TryComplete(new CharacterPickResult("two", "Two", false)), Is.False);
            Assert.That(pending.Result.Id, Is.EqualTo("one"), "resetting an open gate orphaned nobody");

            this.gate.Reset();
            Assert.That(this.gate.IsCompleted, Is.False);
            Assert.That(this.gate.TryComplete(new CharacterPickResult("three", "Three", true)), Is.True);
            Assert.That(ResultOf(this.gate).Created, Is.True);
        }

        [Test]
        public void Gate_ACancelledWait_LeavesTheGateOpen()
        {
            using (var cancel = new CancellationTokenSource())
            {
                var wait = this.gate.WaitAsync(cancel.Token);
                cancel.Cancel();
                Assert.That(() => wait.Wait(TimeSpan.FromSeconds(5)), Throws.InstanceOf<AggregateException>());
                Assert.That(this.gate.IsCompleted, Is.False);
            }

            Assert.That(this.gate.TryComplete(new CharacterPickResult("id-a", "Alpha", false)), Is.True);
            Assert.That(ResultOf(this.gate).Id, Is.EqualTo("id-a"));
        }
    }
}
