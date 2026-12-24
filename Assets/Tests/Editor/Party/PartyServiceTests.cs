using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Scripts.Nakama.Social;

namespace Tests.Editor.Party
{
    /// <summary>
    /// <see cref="PartyService"/> against a fake <see cref="IPartyRpc"/>. The fake completes
    /// synchronously, so every call here finishes before it returns.
    /// </summary>
    /// <remarks>
    /// The RPC ids and payloads asserted here are the nakama-rpc contract with
    /// <c>backend/nakama/social/party.go</c>; a change to one of them is a wire change, not a
    /// test fix.
    /// </remarks>
    public sealed class PartyServiceTests
    {
        const string Me = "user-a";
        const string Other = "user-b";

        static string Reply(string partyId, string leaderId, params string[] members)
        {
            var list = new List<string>();
            foreach (var m in members) list.Add("\"" + m + "\"");
            return "{\"party_id\":\"" + partyId + "\",\"leader_id\":\"" + leaderId + "\",\"members\":[" +
                   string.Join(",", list) + "],\"member_count\":" + members.Length + ",\"max_members\":4}";
        }

        static T Run<T>(UniTask<T> task) => task.GetAwaiter().GetResult();

        static void Run(UniTask task) => task.GetAwaiter().GetResult();

        static Exception Capture(Func<UniTask> call)
        {
            try
            {
                call().GetAwaiter().GetResult();
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        // ---- RPC ids and payloads --------------------------------------------------------

        [Test]
        public void Create_CallsPartyCreate_WithEmptyObject()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Me, Me));
            var service = new PartyService(rpc);

            Run(service.CreateAsync());

            Assert.That(rpc.Calls, Is.EqualTo(new[] { ("party_create", "{}") }));
        }

        [Test]
        public void Join_CallsPartyJoin_WithPartyId()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Other, Other, Me));
            var service = new PartyService(rpc);

            Run(service.JoinAsync("p1"));

            Assert.That(rpc.Calls, Is.EqualTo(new[] { ("party_join", "{\"party_id\":\"p1\"}") }));
        }

        [Test]
        public void Leave_CallsPartyLeave_WithEmptyObject()
        {
            var rpc = new FakePartyRpc().Then("{\"member_count\":0,\"max_members\":4}");
            var service = new PartyService(rpc);

            Run(service.LeaveAsync());

            Assert.That(rpc.Calls, Is.EqualTo(new[] { ("party_leave", "{}") }));
        }

        [Test]
        public void Get_CallsPartyGet_WithPartyId()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Other, Other));
            var service = new PartyService(rpc);

            Run(service.GetAsync("p1"));

            Assert.That(rpc.Calls, Is.EqualTo(new[] { ("party_get", "{\"party_id\":\"p1\"}") }));
        }

        // ---- parsing ----------------------------------------------------------------------

        [Test]
        public void Reply_IsParsed_IntoIdLeaderAndMembersInOrder()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Other, Other, Me, "user-c"));
            var service = new PartyService(rpc);

            var info = Run(service.GetAsync("p1"));

            Assert.That(info.PartyId, Is.EqualTo("p1"));
            Assert.That(info.LeaderId, Is.EqualTo(Other));
            Assert.That(info.Members, Is.EqualTo(new[] { Other, Me, "user-c" }));
            Assert.That(info.HasRoom, Is.True);
        }

        [Test]
        public void Reply_SkipsEmptyAndNonStringMemberIds()
        {
            var rpc = new FakePartyRpc().Then(
                "{\"party_id\":\"p1\",\"leader_id\":\"user-a\",\"members\":[\"user-a\",\"\",7,\"user-b\"]}");
            var service = new PartyService(rpc);

            var info = Run(service.GetAsync("p1"));

            Assert.That(info.Members, Is.EqualTo(new[] { Me, Other }));
        }

        [Test]
        public void Reply_WithFourMembers_HasNoRoom()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Me, Me, Other, "user-c", "user-d"));
            var service = new PartyService(rpc);

            var info = Run(service.GetAsync("p1"));

            Assert.That(info.Members.Count, Is.EqualTo(PartyService.MaxMembers));
            Assert.That(info.HasRoom, Is.False);
        }

        [Test]
        public void Reply_ThatIsNotJson_IsAPartyException()
        {
            var rpc = new FakePartyRpc().Then("not json");
            var service = new PartyService(rpc);

            var ex = Capture(() => service.CreateAsync());

            Assert.That(ex, Is.TypeOf<PartyException>());
            StringAssert.Contains("party_create", ex.Message);
        }

        [Test]
        public void Reply_ThatIsEmpty_IsAPartyException()
        {
            var rpc = new FakePartyRpc().Then(string.Empty);
            var service = new PartyService(rpc);

            Assert.That(Capture(() => service.CreateAsync()), Is.TypeOf<PartyException>());
        }

        [Test]
        public void Reply_ThatIsNull_IsAPartyException()
        {
            var rpc = new FakePartyRpc().Then(null);
            var service = new PartyService(rpc);

            Assert.That(Capture(() => service.JoinAsync("p1")), Is.TypeOf<PartyException>());
        }

        [Test]
        public void Reply_WithoutPartyId_IsAPartyException()
        {
            var rpc = new FakePartyRpc().Then("{\"leader_id\":\"user-a\",\"members\":[\"user-a\"]}");
            var service = new PartyService(rpc);

            var ex = Capture(() => service.GetAsync("p1"));

            Assert.That(ex, Is.TypeOf<PartyException>());
            StringAssert.Contains("party_id", ex.Message);
        }

        // ---- refusal versus transport -------------------------------------------------------

        [Test]
        public void RefusalFromTheSeam_PassesThroughAsPartyException()
        {
            var refusal = new PartyException("party is full", 9);
            var rpc = new FakePartyRpc().ThenThrow(refusal);
            var service = new PartyService(rpc);

            var ex = Capture(() => service.JoinAsync("p1"));

            Assert.That(ex, Is.SameAs(refusal));
            Assert.That(((PartyException)ex).GrpcStatusCode, Is.EqualTo(9));
        }

        [Test]
        public void TransportFailureFromTheSeam_StaysInvalidOperationException()
        {
            var failure = new InvalidOperationException("Nakama unreachable");
            var rpc = new FakePartyRpc().ThenThrow(failure);
            var service = new PartyService(rpc);

            var ex = Capture(() => service.CreateAsync());

            Assert.That(ex, Is.SameAs(failure));
        }

        [Test]
        public void FailedLeave_KeepsTheCurrentParty()
        {
            var rpc = new FakePartyRpc()
                .Then(Reply("p1", Me, Me))
                .ThenThrow(new InvalidOperationException("Nakama unreachable"));
            var service = new PartyService(rpc);
            Run(service.CreateAsync());
            var changes = CountChanges(service);

            Assert.That(Capture(() => service.LeaveAsync()), Is.TypeOf<InvalidOperationException>());

            Assert.That(service.Current.HasValue, Is.True);
            Assert.That(service.Current.Value.PartyId, Is.EqualTo("p1"));
            Assert.That(changes.Count, Is.EqualTo(0));
        }

        // ---- cancel and argument checks ------------------------------------------------------

        [Test]
        public void CancelBeforeTheCall_ThrowsOperationCanceled_AndSendsNothing()
        {
            var rpc = new FakePartyRpc().Then(Reply("p1", Me, Me));
            var service = new PartyService(rpc);
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();

                Assert.That(Capture(() => service.CreateAsync(cts.Token)), Is.InstanceOf<OperationCanceledException>());
                Assert.That(Capture(() => service.JoinAsync("p1", cts.Token)), Is.InstanceOf<OperationCanceledException>());
                Assert.That(Capture(() => service.GetAsync("p1", cts.Token)), Is.InstanceOf<OperationCanceledException>());
                Assert.That(Capture(() => service.LeaveAsync(cts.Token)), Is.InstanceOf<OperationCanceledException>());
            }

            Assert.That(rpc.Calls, Is.Empty);
            Assert.That(service.Current.HasValue, Is.False);
        }

        [Test]
        public void CancelFromTheSeam_StaysOperationCanceled()
        {
            var rpc = new FakePartyRpc().ThenThrow(new OperationCanceledException());
            var service = new PartyService(rpc);

            Assert.That(Capture(() => service.CreateAsync()), Is.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void EmptyPartyId_ThrowsArgumentException_Synchronously_AndSendsNothing()
        {
            var rpc = new FakePartyRpc();
            var service = new PartyService(rpc);

            Assert.Throws<ArgumentException>(() => service.JoinAsync(string.Empty));
            Assert.Throws<ArgumentException>(() => service.JoinAsync(null));
            Assert.Throws<ArgumentException>(() => service.GetAsync(string.Empty));
            Assert.Throws<ArgumentException>(() => service.GetAsync(null));

            Assert.That(rpc.Calls, Is.Empty);
        }

        [Test]
        public void NullSeam_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new PartyService((IPartyRpc)null));
        }

        // ---- Current and Changed -------------------------------------------------------------

        [Test]
        public void UserId_ComesFromTheSeam()
        {
            var rpc = new FakePartyRpc { UserId = Me };
            var service = new PartyService(rpc);

            Assert.That(service.UserId, Is.EqualTo(Me));
            rpc.UserId = null;
            Assert.That(service.UserId, Is.Null);
        }

        [Test]
        public void Current_StartsEmpty()
        {
            var service = new PartyService(new FakePartyRpc());

            Assert.That(service.Current.HasValue, Is.False);
        }

        [Test]
        public void Create_SetsCurrent_AndRaisesChangedOnce()
        {
            var rpc = new FakePartyRpc { UserId = Me }.Then(Reply("p1", Me, Me));
            var service = new PartyService(rpc);
            var changes = CountChanges(service);

            var info = Run(service.CreateAsync());

            Assert.That(service.Current.HasValue, Is.True);
            Assert.That(service.Current.Value.SameAs(info), Is.True);
            Assert.That(changes.Count, Is.EqualTo(1));
        }

        [Test]
        public void Join_SetsCurrent_AndRaisesChanged()
        {
            var rpc = new FakePartyRpc { UserId = Me }.Then(Reply("p1", Other, Other, Me));
            var service = new PartyService(rpc);
            var changes = CountChanges(service);

            Run(service.JoinAsync("p1"));

            Assert.That(service.Current.Value.PartyId, Is.EqualTo("p1"));
            Assert.That(service.Current.Value.LeaderId, Is.EqualTo(Other));
            Assert.That(changes.Count, Is.EqualTo(1));
        }

        [Test]
        public void RejoiningTheSameParty_WithTheSameMembers_DoesNotRaiseChanged()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Other, Other, Me))
                .Then(Reply("p1", Other, Other, Me));
            var service = new PartyService(rpc);
            Run(service.JoinAsync("p1"));
            var changes = CountChanges(service);

            Run(service.JoinAsync("p1"));

            Assert.That(changes.Count, Is.EqualTo(0));
        }

        [Test]
        public void GetOfTheCurrentParty_UpdatesCurrent_OnlyWhenItChanged()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Me, Me))
                .Then(Reply("p1", Me, Me))
                .Then(Reply("p1", Me, Me, Other));
            var service = new PartyService(rpc);
            Run(service.CreateAsync());
            var changes = CountChanges(service);

            Run(service.GetAsync("p1"));
            Assert.That(changes.Count, Is.EqualTo(0), "an identical reply is not a change");

            Run(service.GetAsync("p1"));
            Assert.That(changes.Count, Is.EqualTo(1), "a new member is a change");
            Assert.That(service.Current.Value.Members, Is.EqualTo(new[] { Me, Other }));
        }

        [Test]
        public void GetOfTheCurrentParty_SeesALeadershipTransfer()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Other, Other, Me))
                .Then(Reply("p1", Me, Me));
            var service = new PartyService(rpc);
            Run(service.JoinAsync("p1"));
            var changes = CountChanges(service);

            Run(service.GetAsync("p1"));

            Assert.That(service.Current.Value.LeaderId, Is.EqualTo(Me));
            Assert.That(changes.Count, Is.EqualTo(1));
        }

        [Test]
        public void GetOfAnotherParty_LeavesCurrentAlone()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Me, Me))
                .Then(Reply("p2", Other, Other, Me));
            var service = new PartyService(rpc);
            Run(service.CreateAsync());
            var changes = CountChanges(service);

            var other = Run(service.GetAsync("p2"));

            Assert.That(other.PartyId, Is.EqualTo("p2"));
            Assert.That(service.Current.Value.PartyId, Is.EqualTo("p1"));
            Assert.That(changes.Count, Is.EqualTo(0));
        }

        [Test]
        public void GetWithNoCurrentParty_AdoptsIt_WhenTheCallerIsAMember()
        {
            var rpc = new FakePartyRpc { UserId = Me }.Then(Reply("p1", Other, Other, Me));
            var service = new PartyService(rpc);
            var changes = CountChanges(service);

            Run(service.GetAsync("p1"));

            Assert.That(service.Current.Value.PartyId, Is.EqualTo("p1"));
            Assert.That(changes.Count, Is.EqualTo(1));
        }

        [Test]
        public void GetWithNoCurrentParty_IgnoresIt_WhenTheCallerIsNotAMember()
        {
            var rpc = new FakePartyRpc { UserId = Me }.Then(Reply("p1", Other, Other));
            var service = new PartyService(rpc);
            var changes = CountChanges(service);

            Run(service.GetAsync("p1"));

            Assert.That(service.Current.HasValue, Is.False);
            Assert.That(changes.Count, Is.EqualTo(0));
        }

        [Test]
        public void GetWithNoCurrentParty_IgnoresIt_WhenNotAuthenticated()
        {
            var rpc = new FakePartyRpc { UserId = null }.Then(Reply("p1", Other, Other));
            var service = new PartyService(rpc);

            Run(service.GetAsync("p1"));

            Assert.That(service.Current.HasValue, Is.False);
        }

        [Test]
        public void Leave_ClearsCurrent_AndRaisesChanged_OnlyTheFirstTime()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Me, Me))
                .Then("{\"member_count\":0,\"max_members\":4}")
                .Then("{\"member_count\":0,\"max_members\":4}");
            var service = new PartyService(rpc);
            Run(service.CreateAsync());
            var changes = CountChanges(service);

            Run(service.LeaveAsync());
            Assert.That(service.Current.HasValue, Is.False);
            Assert.That(changes.Count, Is.EqualTo(1));

            Run(service.LeaveAsync());
            Assert.That(changes.Count, Is.EqualTo(1), "already in no party");
        }

        [Test]
        public void FailedJoin_KeepsTheCurrentParty()
        {
            var rpc = new FakePartyRpc { UserId = Me }
                .Then(Reply("p1", Me, Me))
                .ThenThrow(new PartyException("already in a party", 9));
            var service = new PartyService(rpc);
            Run(service.CreateAsync());
            var changes = CountChanges(service);

            Assert.That(Capture(() => service.JoinAsync("p2")), Is.TypeOf<PartyException>());

            Assert.That(service.Current.Value.PartyId, Is.EqualTo("p1"));
            Assert.That(changes.Count, Is.EqualTo(0));
        }

        // ---- helpers ------------------------------------------------------------------------

        static List<int> CountChanges(PartyService service)
        {
            var changes = new List<int>();
            service.Changed += () => changes.Add(changes.Count);
            return changes;
        }

        /// <summary>
        /// Records each (rpcId, payload) and answers from a script, synchronously.
        /// </summary>
        sealed class FakePartyRpc : IPartyRpc
        {
            readonly Queue<Func<UniTask<string>>> _script = new Queue<Func<UniTask<string>>>();

            public List<(string RpcId, string Payload)> Calls { get; } = new List<(string, string)>();

            public string UserId { get; set; }

            public FakePartyRpc Then(string reply)
            {
                _script.Enqueue(() => UniTask.FromResult(reply));
                return this;
            }

            public FakePartyRpc ThenThrow(Exception ex)
            {
                _script.Enqueue(() => UniTask.FromException<string>(ex));
                return this;
            }

            public UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
            {
                Calls.Add((rpcId, payload));
                if (_script.Count == 0)
                {
                    throw new InvalidOperationException("unscripted party RPC: " + rpcId + " " + payload);
                }
                return _script.Dequeue()();
            }
        }
    }
}
