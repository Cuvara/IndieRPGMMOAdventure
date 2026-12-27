namespace Tests.Editor.UI.Settings
{
    using System;
    using System.Collections.Generic;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.UI.Settings;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class SettingsScreenOpenerTests : SettingsTestContext
    {
        [Test]
        public void Open_PushesSettingsWhenStackIsEmpty()
        {
            var navigator = new FakeNavigator { NextScreen = this.ViewModel };
            LogAssert.Expect(LogType.Log, "[Settings] entry pressed: opening");
            new SettingsScreenOpener(navigator).Open();
            Assert.That(navigator.Pushed, Is.EqualTo(new[] { typeof(SettingsViewModel) }));
            Assert.That(navigator.Pops, Is.Zero);
            Assert.That(navigator.Top, Is.SameAs(this.ViewModel));
        }

        [Test]
        public void Open_PushesSettingsWhenAnotherScreenIsOnTop()
        {
            var navigator = new FakeNavigator { Top = new OtherScreen(), NextScreen = this.ViewModel };
            new SettingsScreenOpener(navigator).Open();
            Assert.That(navigator.Pushed, Is.EqualTo(new[] { typeof(SettingsViewModel) }));
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void Open_AfterCompletedPush_DoesNotPopOrPushAgain()
        {
            var navigator = new FakeNavigator { NextScreen = this.ViewModel };
            var opener = new SettingsScreenOpener(navigator);
            opener.Open();
            Assert.That(navigator.Top, Is.SameAs(this.ViewModel), "the first push completed");

            LogAssert.Expect(LogType.Log, "[Settings] entry pressed: ignored (already open)");
            opener.Open();

            Assert.That(navigator.Pushed, Is.EqualTo(new[] { typeof(SettingsViewModel) }));
            Assert.That(navigator.Pops, Is.Zero, "a duplicate click must leave Settings open");
            Assert.That(navigator.Top, Is.SameAs(this.ViewModel));
        }

        [Test]
        public void Open_WhenSettingsIsAlreadyOnTop_DoesNothing()
        {
            var navigator = new FakeNavigator { Top = this.ViewModel };
            new SettingsScreenOpener(navigator).Open();
            Assert.That(navigator.Pops, Is.Zero);
            Assert.That(navigator.Pushed, Is.Empty);
        }

        [Test]
        public void Open_SkipsBusyPress_AndAcceptsANewPressAfterBusyClears()
        {
            var navigator = new FakeNavigator { IsBusy = true, NextScreen = this.ViewModel };
            var opener = new SettingsScreenOpener(navigator);
            LogAssert.Expect(LogType.Log, "[Settings] entry pressed: ignored (busy)");
            opener.Open();
            Assert.That(navigator.Pushed, Is.Empty);
            Assert.That(navigator.Pops, Is.Zero);

            navigator.IsBusy = false;
            Assert.That(navigator.Pushed, Is.Empty, "the busy press was dropped, not queued");
            opener.Open();
            Assert.That(navigator.Pushed.Count, Is.EqualTo(1));
        }

        [Test]
        public void Open_SkipsPressesWhilePushIsInFlight_AndStaysOpenAfterCompletion()
        {
            var held = new UniTaskCompletionSource();
            // IsBusy deliberately stays false: the opener must protect its own in-flight push.
            var navigator = new FakeNavigator { Held = held, NextScreen = this.ViewModel };
            var opener = new SettingsScreenOpener(navigator);
            try
            {
                opener.Open();
                LogAssert.Expect(LogType.Log, "[Settings] entry pressed: ignored (opening)");
                opener.Open();
                LogAssert.Expect(LogType.Log, "[Settings] entry pressed: ignored (opening)");
                opener.Open();
                Assert.That(navigator.Pushed.Count, Is.EqualTo(1));
                Assert.That(navigator.Top, Is.Null, "the first push is still in flight");
            }
            finally { held.TrySetResult(); }
            navigator.Held = null;
            opener.Open();
            Assert.That(navigator.Pushed.Count, Is.EqualTo(1));
            Assert.That(navigator.Pops, Is.Zero);
            Assert.That(navigator.Top, Is.SameAs(this.ViewModel));
        }

        [Test]
        public void Open_AfterSettingsWasClosed_CanPushAgain()
        {
            var navigator = new FakeNavigator { NextScreen = this.ViewModel };
            var opener = new SettingsScreenOpener(navigator);
            opener.Open();
            navigator.Top = null; // The screen's Back command closed it.
            opener.Open();
            Assert.That(navigator.Pushed.Count, Is.EqualTo(2));
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void Open_NavigationFailure_IsContainedAndWarnsOnlyOnce_ThenRecovers()
        {
            var navigator = new FakeNavigator
            {
                NextScreen = this.ViewModel,
                PushException = new InvalidOperationException("test navigation failure"),
            };
            var opener = new SettingsScreenOpener(navigator);
            var warnings = new List<string>();
            void Observe(string message, string trace, LogType type)
            {
                if (type == LogType.Warning) warnings.Add(message);
            }
            Application.logMessageReceived += Observe;
            try
            {
                Assert.DoesNotThrow(() => opener.Open());
                Assert.DoesNotThrow(() => opener.Open());
                Assert.That(warnings, Is.EqualTo(new[]
                {
                    "[Settings] screen navigation failed (InvalidOperationException).",
                }));
                navigator.PushException = null;
                opener.Open();
                Assert.That(navigator.Top, Is.SameAs(this.ViewModel), "failure releases the in-flight guard");
                Assert.That(navigator.Pushed.Count, Is.EqualTo(3));
                Assert.That(navigator.Pops, Is.Zero);
            }
            finally { Application.logMessageReceived -= Observe; }
        }

        [Test]
        public void Open_CancelledNavigation_IsContained_AndReleasesTheInFlightGuard()
        {
            var navigator = new FakeNavigator { PushException = new OperationCanceledException() };
            var opener = new SettingsScreenOpener(navigator);
            Assert.DoesNotThrow(() => opener.Open());
            navigator.PushException = null;
            navigator.NextScreen = this.ViewModel;
            opener.Open();
            Assert.That(navigator.Pushed.Count, Is.EqualTo(2));
            Assert.That(navigator.Top, Is.SameAs(this.ViewModel));
            Assert.That(navigator.Pops, Is.Zero);
        }

        [Test]
        public void EntryCommand_ExecutesOpenerOncePerExecute_WhileVisible()
        {
            var opener = new CountingOpener();
            var entry = new SettingsEntryViewModel(opener);
            entry.Refresh(true);
            Assert.That(entry.Open.CanExecute, Is.True);
            entry.Open.Execute();
            Assert.That(opener.Calls, Is.EqualTo(1));
            entry.Open.Execute();
            Assert.That(opener.Calls, Is.EqualTo(2));
        }

        [Test]
        public void EntryCommand_IsDisabledBeforeSession_AndAfterSessionEnds()
        {
            var opener = new CountingOpener();
            var entry = new SettingsEntryViewModel(opener);
            Assert.That(entry.Visible, Is.False);
            Assert.That(entry.Open.CanExecute, Is.False);
            entry.Open.Execute();
            Assert.That(opener.Calls, Is.Zero);
            entry.Refresh(true);
            entry.Open.Execute();
            entry.Refresh(false);
            Assert.That(entry.Visible, Is.False);
            Assert.That(entry.Open.CanExecute, Is.False);
            entry.Open.Execute();
            Assert.That(opener.Calls, Is.EqualTo(1));
        }

        private sealed class CountingOpener : ISettingsScreenOpener
        {
            public int Calls;
            public void Open() => this.Calls++;
        }

        private sealed class OtherScreen : Cuvara.UIToolkit.Flow.BaseScreenViewModel { }
    }
}
