using System;
using System.Collections.Generic;
using Cuvara.UIToolkit.Core;
using Cuvara.UIToolkit.Flow;
using NUnit.Framework;
using TestLab;

namespace Tests.Editor
{
    /// <summary>
    /// The testlab screen-capture action's pure parts (docs/TESTLAB.md, "Screen capture"): the
    /// command-line parsing, the <c>open_screen</c> plan action and the push / capture / pop
    /// sequencing, the last against a fake host so no scene is needed.
    /// </summary>
    public sealed class ScreenCaptureTests
    {
        private static TestLabPlan Plan(string actions) =>
            TestLabPlan.Parse("{\"schema\":\"rpg.testlab.plan.v1\",\"scenario_id\":\"t\",\"actions\":" + actions + "}");

        // ---- command-line arguments ----------------------------------------------------------

        [TestCase((string)null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(" , ,, ")]
        public void Args_WithNoKeys_AreUnusedAndSucceed(string keysArg)
        {
            Assert.That(ScreenCaptureArgs.TryParse(keysArg, null, out var keys, out var phase, out var error), Is.True);
            Assert.That(keys, Is.Empty);
            Assert.That(phase, Is.EqualTo(ScreenCapturePhase.InWorld));
            Assert.That(error, Is.Null);
        }

        [Test]
        public void Args_TrimSpaces_DropEmptyEntriesAndTrailingComma()
        {
            Assert.That(ScreenCaptureArgs.TryParse(" Shop , Inventory,, Quests ,", null, out var keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "Shop", "Inventory", "Quests" }));
        }

        [Test]
        public void Args_DuplicateKeys_AreKeptOnceInFirstSeenOrder()
        {
            Assert.That(ScreenCaptureArgs.TryParse("B,A,B,A,C", null, out var keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "B", "A", "C" }));

            // Keys are matched exactly, so a different case is a different key.
            Assert.That(ScreenCaptureArgs.TryParse("shop,Shop", null, out keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "shop", "Shop" }));
        }

        [Test]
        public void Args_KeyWithModel_IsKeptAsOneNormalisedEntry()
        {
            Assert.That(ScreenCaptureArgs.TryParse("Shop=vendor_01, Inventory , Shop = vendor_01", null, out var keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "Shop=vendor_01", "Inventory" }), "spaces around '=' are trimmed, so the repeat is dropped");

            // The same screen with another model is another capture.
            Assert.That(ScreenCaptureArgs.TryParse("Shop=a,Shop=b,Shop", null, out keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "Shop=a", "Shop=b", "Shop" }));
        }

        [Test]
        public void Args_ModelWithEquals_SplitsAtTheFirstEquals()
        {
            Assert.That(ScreenCaptureArgs.TryParse("Shop=a=b", null, out var keys, out _, out _), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "Shop=a=b" }));
        }

        [Test]
        public void Args_MalformedModelEntry_IsKeptAsWrittenToBeReportedLater()
        {
            Assert.That(ScreenCaptureArgs.TryParse("Shop=, =x,Quests", null, out var keys, out _, out var error), Is.True);
            Assert.That(keys, Is.EqualTo(new[] { "Shop=", "=x", "Quests" }));
            Assert.That(error, Is.Null);
        }

        // ---- key[=model] entries -------------------------------------------------------------

        [TestCase("Shop", "Shop", null)]
        [TestCase("  Shop  ", "Shop", null)]
        [TestCase("Shop=vendor_01", "Shop", "vendor_01")]
        [TestCase(" Shop = vendor 01 ", "Shop", "vendor 01")]
        [TestCase("Shop=a=b", "Shop", "a=b")]
        [TestCase("Shop=a==", "Shop", "a==")]
        public void Request_Parse_SplitsAtTheFirstEqualsAndTrims(string entry, string key, string model)
        {
            var request = ScreenRequest.Parse(entry);
            Assert.That(request.Error, Is.Null);
            Assert.That(request.Key, Is.EqualTo(key));
            Assert.That(request.Model, Is.EqualTo(model));
        }

        [TestCase("Shop=", "Shop", "empty model")]
        [TestCase("Shop=   ", "Shop", "empty model")]
        [TestCase("=vendor", "=vendor", "empty key")]
        [TestCase("=", "=", "empty key")]
        public void Request_Parse_RefusesAnEmptyKeyOrModel(string entry, string key, string reason)
        {
            var request = ScreenRequest.Parse(entry);
            Assert.That(request.Error, Does.Contain(reason));
            Assert.That(request.Model, Is.Null, "a refused entry must never open the screen without its model");
            Assert.That(request.Key, Is.EqualTo(key));
        }

        [Test]
        public void Request_Of_BlankModelMeansNone()
        {
            Assert.That(ScreenRequest.Of("Shop", null).Model, Is.Null);
            Assert.That(ScreenRequest.Of("Shop", "").Model, Is.Null);
            Assert.That(ScreenRequest.Of("Shop", "  ").Model, Is.Null);
            Assert.That(ScreenRequest.Of(" Shop ", " v1 ").Key, Is.EqualTo("Shop"));
            Assert.That(ScreenRequest.Of(" Shop ", " v1 ").Model, Is.EqualTo("v1"));
        }

        [Test]
        public void Request_ToString_RoundTripsThroughParse()
        {
            Assert.That(ScreenRequest.Parse("Shop").ToString(), Is.EqualTo("Shop"));
            Assert.That(ScreenRequest.Parse("Shop = a=b").ToString(), Is.EqualTo("Shop=a=b"));
        }

        // ---- the model type a screen takes ---------------------------------------------------

        private abstract class FakePresenter : IUIToolkitScreenPresenter
        {
            public ScreenLifecycleState State => default;

            public ScreenOptions Options => default;

            public IUIToolkitView View => null;
        }

        private sealed class NoModelPresenter : FakePresenter
        {
        }

        private sealed class StringModelPresenter : FakePresenter, IUIToolkitScreenPresenter<string>
        {
        }

        private sealed class IntModelPresenter : FakePresenter, IUIToolkitScreenPresenter<int>
        {
        }

        private sealed class ObjectModelPresenter : FakePresenter, IUIToolkitScreenPresenter<object>
        {
        }

        [Test]
        public void Model_StringAndBaseTypePresenters_AcceptAStringModel()
        {
            Assert.That(ScreenModelCheck.TryAcceptString(typeof(StringModelPresenter), "Shop", out var error), Is.True);
            Assert.That(error, Is.Null);

            // IUIToolkitScreenPresenter<in TModel> is contravariant, so PushAsync<T, string> is valid for it.
            Assert.That(ScreenModelCheck.TryAcceptString(typeof(ObjectModelPresenter), "Any", out error), Is.True);
        }

        [Test]
        public void Model_NonStringPresenter_IsRefusedAndNamesTheModelType()
        {
            Assert.That(ScreenModelCheck.TryAcceptString(typeof(IntModelPresenter), "Quest", out var error), Is.False);
            Assert.That(error, Does.Contain("Quest").And.Contain("Int32").And.Contain("not string"));
        }

        [Test]
        public void Model_PresenterWithoutAModel_IsRefusedAndSaysSo()
        {
            Assert.That(ScreenModelCheck.TryAcceptString(typeof(NoModelPresenter), "Menu", out var error), Is.False);
            Assert.That(error, Does.Contain("Menu").And.Contain("takes no model"));
        }

        [Test]
        public void Model_NullPresenter_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ScreenModelCheck.TryAcceptString(null, "x", out _));
        }

        [TestCase(null, ScreenCapturePhase.InWorld)]
        [TestCase("", ScreenCapturePhase.InWorld)]
        [TestCase("in_world", ScreenCapturePhase.InWorld)]
        [TestCase("pre_auth", ScreenCapturePhase.PreAuth)]
        [TestCase(" PRE_AUTH ", ScreenCapturePhase.PreAuth)]
        public void Args_Phase_IsParsed(string phaseArg, ScreenCapturePhase expected)
        {
            Assert.That(ScreenCaptureArgs.TryParse("Shop", phaseArg, out var keys, out var phase, out var error), Is.True);
            Assert.That(phase, Is.EqualTo(expected));
            Assert.That(keys, Is.EqualTo(new[] { "Shop" }));
            Assert.That(error, Is.Null);
        }

        [Test]
        public void Args_InvalidPhase_IsRefusedAndNamesTheValue()
        {
            Assert.That(ScreenCaptureArgs.TryParse("Shop", "later", out var keys, out var phase, out var error), Is.False);
            Assert.That(keys, Is.Empty, "a refused argument must not leave screens queued");
            Assert.That(phase, Is.EqualTo(ScreenCapturePhase.InWorld));
            Assert.That(error, Does.Contain("later").And.Contain("pre_auth").And.Contain("in_world"));
        }

        [Test]
        public void Args_InvalidPhaseWithoutKeys_IsIgnored()
        {
            Assert.That(ScreenCaptureArgs.TryParse(null, "later", out var keys, out _, out var error), Is.True);
            Assert.That(keys, Is.Empty);
            Assert.That(error, Is.Null);
        }

        // ---- plan action ---------------------------------------------------------------------

        [Test]
        public void Plan_OpenScreen_IsAKnownOneShotWithItsKey()
        {
            Assert.That(TestLabAction.IsKnownKind(TestLabAction.OpenScreen), Is.True);
            Assert.That(TestLabAction.IsOneShot(TestLabAction.OpenScreen), Is.True);
            Assert.That(TestLabAction.OpenScreen, Is.EqualTo("open_screen"));

            var plan = Plan("[{\"t0\":2.5,\"kind\":\"open_screen\",\"screen\":\"UI/Shop\"}]");
            Assert.That(plan.actions, Has.Length.EqualTo(1));
            Assert.That(plan.actions[0].kind, Is.EqualTo("open_screen"));
            Assert.That(plan.actions[0].screen, Is.EqualTo("UI/Shop"));
            Assert.That(plan.actions[0].t0, Is.EqualTo(2.5f));
        }

        [Test]
        public void Plan_OpenScreen_CarriesAnOptionalModel()
        {
            var plan = Plan("[{\"t0\":2,\"kind\":\"open_screen\",\"screen\":\"Shop\",\"model\":\"vendor_01\"}," +
                            "{\"t0\":3,\"kind\":\"open_screen\",\"screen\":\"Menu\"}]");
            Assert.That(plan.actions[0].model, Is.EqualTo("vendor_01"));
            Assert.That(plan.actions[1].model, Is.Empty, "no model means none");
        }

        [TestCase("[{\"t0\":1,\"kind\":\"open_screen\"}]")]
        [TestCase("[{\"t0\":1,\"kind\":\"open_screen\",\"screen\":\"\"}]")]
        [TestCase("[{\"t0\":1,\"kind\":\"open_screen\",\"screen\":\"  \"}]")]
        public void Plan_OpenScreenWithoutAKey_IsRefused(string actions)
        {
            var ex = Assert.Throws<FormatException>(() => Plan(actions));
            Assert.That(ex.Message, Does.Contain("open_screen").And.Contain("screen"));
        }

        [Test]
        public void Plan_ExistingKinds_KeepTheirMeaning()
        {
            foreach (string kind in new[] { TestLabAction.Stall, TestLabAction.Quit, TestLabAction.Reconnect })
            {
                Assert.That(TestLabAction.IsOneShot(kind), Is.True, kind);
                Assert.That(TestLabAction.IsKnownKind(kind), Is.True, kind);
            }

            foreach (string kind in new[]
                     {
                         TestLabAction.CastNearestEnemy, TestLabAction.CastForward, TestLabAction.Jump,
                         TestLabAction.CastAtPoint, TestLabAction.CastSpam,
                     })
            {
                Assert.That(TestLabAction.IsOneShot(kind), Is.False, kind);
                Assert.That(TestLabAction.IsKnownKind(kind), Is.True, kind);
            }

            Assert.That(TestLabAction.IsKnownKind("dance"), Is.False);
            Assert.That(Plan("[{\"t0\":1,\"kind\":\"stall\",\"ms\":10}]").actions[0].screen, Is.Empty);
        }

        // ---- sequencing ----------------------------------------------------------------------

        private sealed class FakeHost : IScreenCaptureHost
        {
            public int Frame;
            public readonly List<string> Log = new List<string>();
            public readonly List<string> Models = new List<string>();
            public readonly HashSet<string> UnknownKeys = new HashSet<string>();
            public readonly HashSet<string> ThrowOnPush = new HashSet<string>();
            public readonly HashSet<string> FailPush = new HashSet<string>();
            public bool ThrowOnCapture;
            public int PushPolls;
            public int PopPolls;

            private int pendingLeft;
            private bool popping;
            private bool failNext;

            public bool TryPush(string key, string model, out string error)
            {
                error = null;
                this.Log.Add($"push:{key}@{this.Frame}");
                this.Models.Add(model ?? "<none>");
                if (this.ThrowOnPush.Contains(key))
                {
                    throw new InvalidOperationException("boom " + key);
                }

                if (this.UnknownKeys.Contains(key))
                {
                    error = "no registered screen with key '" + key + "'";
                    return false;
                }

                this.popping = false;
                this.pendingLeft = this.PushPolls;
                this.failNext = this.FailPush.Contains(key);
                return true;
            }

            public ScreenOpStatus Poll(out string error)
            {
                error = null;
                if (this.pendingLeft > 0)
                {
                    this.pendingLeft--;
                    return ScreenOpStatus.Pending;
                }

                if (this.failNext)
                {
                    this.failNext = false;
                    error = "view asset missing";
                    return ScreenOpStatus.Failed;
                }

                return ScreenOpStatus.Done;
            }

            public void Capture(string label)
            {
                this.Log.Add($"capture:{label}@{this.Frame}");
                if (this.ThrowOnCapture)
                {
                    throw new InvalidOperationException("no screen");
                }
            }

            public bool TryPop(out string error)
            {
                error = null;
                this.Log.Add($"pop@{this.Frame}");
                this.popping = true;
                this.pendingLeft = this.PopPolls;
                return true;
            }

            public bool IsPopping => this.popping;
        }

        private static (ScreenCaptureSequence seq, FakeHost host, List<string> events) Make(int hold = 1)
        {
            var host = new FakeHost();
            var events = new List<string>();
            var seq = new ScreenCaptureSequence(host, (kind, key, detail) =>
                events.Add(kind + ":" + key + (detail != null ? ":" + detail : string.Empty) + "@" + host.Frame), hold);
            return (seq, host, events);
        }

        private static void Run(ScreenCaptureSequence seq, FakeHost host, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                host.Frame = i;
                seq.Step();
            }
        }

        [Test]
        public void Sequence_WithNothingQueued_DoesNothing()
        {
            var (seq, host, events) = Make();
            Run(seq, host, 10);
            Assert.That(host.Log, Is.Empty);
            Assert.That(events, Is.Empty);
            Assert.That(seq.Active, Is.False);
            Assert.That(seq.Completed, Is.EqualTo(0));
            Assert.That(seq.Failed, Is.EqualTo(0));

            seq.Enqueue(null);
            seq.Enqueue("  ");
            Assert.That(seq.Active, Is.False);
        }

        [Test]
        public void Sequence_OneScreen_PushCaptureThenPopOnALaterFrame()
        {
            var (seq, host, events) = Make();
            seq.Enqueue("Shop");
            Run(seq, host, 8);

            // f0 push; f1 push completes (open); f2 one held frame passes -> capture; f3 pop; f4 pop completes.
            Assert.That(host.Log, Is.EqualTo(new[] { "push:Shop@0", "capture:screen-Shop@2", "pop@3" }));
            Assert.That(events, Is.EqualTo(new[] { "screen_open:Shop@1", "screen_close:Shop@4" }));
            Assert.That(seq.Completed, Is.EqualTo(1));
            Assert.That(seq.Failed, Is.EqualTo(0));
            Assert.That(seq.Active, Is.False);
        }

        [Test]
        public void Sequence_WaitsForASlowPushBeforeCountingTheHold()
        {
            var (seq, host, events) = Make(hold: 2);
            host.PushPolls = 3;
            seq.Enqueue("Shop");
            Run(seq, host, 20);

            // push f0; polls f1..f3 pending; f4 done (open); held f5, f6 -> capture f6; pop f7; closed f8.
            Assert.That(host.Log, Is.EqualTo(new[] { "push:Shop@0", "capture:screen-Shop@6", "pop@7" }));
            Assert.That(events[0], Is.EqualTo("screen_open:Shop@4"));
            Assert.That(events[1], Is.EqualTo("screen_close:Shop@8"));
        }

        [Test]
        public void Sequence_HoldBelowOne_StillWaitsAFrame()
        {
            var (seq, host, _) = Make(hold: 0);
            seq.Enqueue("Shop");
            Run(seq, host, 8);

            // open at f1, so the earliest capture is f2: never the frame the push completed in.
            Assert.That(host.Log[1], Is.EqualTo("capture:screen-Shop@2"));
        }

        [Test]
        public void Sequence_Pop_IsAlwaysAfterTheCaptureFrame()
        {
            foreach (int hold in new[] { 0, 1, 2, 5 })
            {
                var (seq, host, _) = Make(hold);
                seq.Enqueue("A");
                Run(seq, host, 30);

                int capture = FrameOf(host.Log, "capture:");
                int pop = FrameOf(host.Log, "pop@");
                Assert.That(pop, Is.GreaterThan(capture), "hold " + hold);
            }
        }

        [Test]
        public void Sequence_SeveralKeys_RunOneAtATimeInOrder()
        {
            var (seq, host, events) = Make();
            host.PopPolls = 2;
            seq.Enqueue("A");
            seq.Enqueue("B");
            seq.Enqueue("C");
            Run(seq, host, 60);

            Assert.That(host.Log.FindAll(l => l.StartsWith("push:", StringComparison.Ordinal)),
                Has.Count.EqualTo(3));
            Assert.That(host.Log.ConvertAll(l => l.Split('@')[0]), Is.EqualTo(new[]
            {
                "push:A", "capture:screen-A", "pop",
                "push:B", "capture:screen-B", "pop",
                "push:C", "capture:screen-C", "pop",
            }));

            // A screen is closed before the next one is pushed.
            Assert.That(events.ConvertAll(e => e.Split('@')[0]), Is.EqualTo(new[]
            {
                "screen_open:A", "screen_close:A", "screen_open:B", "screen_close:B", "screen_open:C", "screen_close:C",
            }));
            Assert.That(FrameOf(events, "screen_close:A"), Is.LessThan(FrameOf(host.Log, "push:B")));
            Assert.That(seq.Completed, Is.EqualTo(3));
        }

        [Test]
        public void Sequence_KeysEnqueuedLater_AreRunAfterTheCurrentOne()
        {
            var (seq, host, _) = Make();
            seq.Enqueue("A");
            Run(seq, host, 3);
            Assert.That(seq.Current, Is.EqualTo("A"));
            Assert.That(seq.Active, Is.True);

            seq.Enqueue("B");
            for (int i = 3; i < 30; i++)
            {
                host.Frame = i;
                seq.Step();
            }

            Assert.That(host.Log.ConvertAll(l => l.Split('@')[0]), Is.EqualTo(new[]
            {
                "push:A", "capture:screen-A", "pop", "push:B", "capture:screen-B", "pop",
            }));
        }

        [Test]
        public void Sequence_UnknownKey_IsReportedAndSkippedWithoutLosingAFrame()
        {
            var (seq, host, events) = Make();
            host.UnknownKeys.Add("Nope");
            seq.Enqueue("Nope");
            seq.Enqueue("Shop");

            Assert.DoesNotThrow(() => Run(seq, host, 8));

            Assert.That(events[0], Does.StartWith("screen_error:Nope:push: no registered screen with key 'Nope'"));
            Assert.That(host.Log[0], Is.EqualTo("push:Nope@0"));
            Assert.That(host.Log[1], Is.EqualTo("push:Shop@0"), "the next key starts in the same frame");
            Assert.That(host.Log.Exists(l => l.StartsWith("capture:screen-Nope", StringComparison.Ordinal)), Is.False);
            Assert.That(host.Log.Exists(l => l.StartsWith("capture:screen-Shop", StringComparison.Ordinal)), Is.True);
            Assert.That(seq.Failed, Is.EqualTo(1));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_KeyWithModel_PushesWithTheModelAndLabelsByKeyOnly()
        {
            var (seq, host, events) = Make();
            seq.Enqueue("Shop=vendor_01");
            Run(seq, host, 8);

            Assert.That(host.Models, Is.EqualTo(new[] { "vendor_01" }));
            Assert.That(host.Log, Is.EqualTo(new[] { "push:Shop@0", "capture:screen-Shop@2", "pop@3" }),
                "the model is an id: it stays out of the screenshot label");
            Assert.That(events, Is.EqualTo(new[] { "screen_open:Shop@1", "screen_close:Shop@4" }));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_KeyWithoutAModel_PushesWithNone()
        {
            var (seq, host, _) = Make();
            seq.Enqueue("Menu");
            seq.Enqueue("Shop", "vendor_02");
            seq.Enqueue("Shop", "");
            Run(seq, host, 40);

            Assert.That(host.Models, Is.EqualTo(new[] { "<none>", "vendor_02", "<none>" }));
            Assert.That(seq.Completed, Is.EqualTo(3));
        }

        [Test]
        public void Sequence_PlanActionModel_IsPassedThroughTheTwoArgumentEnqueue()
        {
            var plan = Plan("[{\"t0\":1,\"kind\":\"open_screen\",\"screen\":\"Shop\",\"model\":\"v9\"}]");
            var (seq, host, _) = Make();
            seq.Enqueue(plan.actions[0].screen, plan.actions[0].model);
            Run(seq, host, 8);

            Assert.That(host.Models, Is.EqualTo(new[] { "v9" }));
        }

        [Test]
        public void Sequence_EmptyModel_IsReportedAndNeverPushedWithoutIt()
        {
            var (seq, host, events) = Make();
            seq.Enqueue("Shop=");
            seq.Enqueue("=x");
            seq.Enqueue("Menu");

            Assert.DoesNotThrow(() => Run(seq, host, 8));

            Assert.That(events[0], Does.StartWith("screen_error:Shop:push: ").And.Contain("empty model"));
            Assert.That(events[1], Does.StartWith("screen_error:=x:push: ").And.Contain("empty key"));
            Assert.That(host.Log.Exists(l => l.StartsWith("push:Shop", StringComparison.Ordinal)), Is.False,
                "a typo must not open the screen without its model");
            Assert.That(host.Models, Is.EqualTo(new[] { "<none>" }), "only Menu reaches the host");
            Assert.That(seq.Failed, Is.EqualTo(2));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_ModelRefusedByTheHost_IsReportedWithItsReasonAndSkipped()
        {
            var (seq, host, events) = Make();
            host.UnknownKeys.Add("Quest");
            seq.Enqueue("Quest=7");
            seq.Enqueue("Shop=v1");
            Run(seq, host, 12);

            Assert.That(events[0], Does.StartWith("screen_error:Quest:push: "));
            Assert.That(host.Models, Is.EqualTo(new[] { "7", "v1" }));
            Assert.That(seq.Failed, Is.EqualTo(1));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_PushThatThrows_IsReportedAndSkipped()
        {
            var (seq, host, events) = Make();
            host.ThrowOnPush.Add("Bad");
            seq.Enqueue("Bad");
            seq.Enqueue("Shop");

            Assert.DoesNotThrow(() => Run(seq, host, 8));
            Assert.That(events[0], Does.StartWith("screen_error:Bad:push: InvalidOperationException: boom Bad"));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_PushThatFailsLater_IsReportedAndTheNextKeyRuns()
        {
            var (seq, host, events) = Make();
            host.FailPush.Add("Broken");
            seq.Enqueue("Broken");
            seq.Enqueue("Shop");
            Run(seq, host, 12);

            Assert.That(events[0], Does.StartWith("screen_error:Broken:push: view asset missing"));
            Assert.That(host.Log.Exists(l => l.StartsWith("capture:screen-Broken", StringComparison.Ordinal)), Is.False);
            Assert.That(host.Log.Exists(l => l.StartsWith("pop@", StringComparison.Ordinal)), Is.True, "Shop is still popped");
            Assert.That(seq.Failed, Is.EqualTo(1));
            Assert.That(seq.Completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_CaptureThatThrows_StillClosesTheScreenAndIsNotCounted()
        {
            var (seq, host, events) = Make();
            host.ThrowOnCapture = true;
            seq.Enqueue("Shop");

            Assert.DoesNotThrow(() => Run(seq, host, 8));
            Assert.That(events.Exists(e => e.StartsWith("screen_error:Shop:capture:", StringComparison.Ordinal)), Is.True);
            Assert.That(host.Log.Exists(l => l.StartsWith("pop@", StringComparison.Ordinal)), Is.True);
            Assert.That(events.Exists(e => e.StartsWith("screen_close:Shop", StringComparison.Ordinal)), Is.True);
            Assert.That(seq.Completed, Is.EqualTo(0));
            Assert.That(seq.Failed, Is.EqualTo(1));
        }

        [TestCase("Shop", "screen-Shop")]
        [TestCase("UI/Shop View", "screen-UI_Shop_View")]
        [TestCase("a.b-c_d", "screen-a.b-c_d")]
        [TestCase("..\\x:y", "screen-.._x_y")]
        [TestCase("", "screen-")]
        [TestCase(null, "screen-")]
        public void Label_IsFileNameSafe(string key, string expected)
        {
            Assert.That(ScreenCaptureSequence.LabelFor(key), Is.EqualTo(expected));
        }

        // Frame number of the first entry that starts with the prefix: entries end in "@<frame>".
        private static int FrameOf(List<string> entries, string prefix)
        {
            foreach (string entry in entries)
            {
                if (entry.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return int.Parse(entry.Substring(entry.LastIndexOf('@') + 1));
                }
            }

            Assert.Fail("no entry starting with " + prefix);
            return -1;
        }
    }
}
