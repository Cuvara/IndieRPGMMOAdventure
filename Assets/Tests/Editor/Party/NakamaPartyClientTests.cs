namespace Tests.Editor.Party
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NUnit.Framework;
    using Scripts.DI;
    using Scripts.Nakama.Social;
    using Scripts.UI.Party;

    /// <summary>
    /// <see cref="NakamaPartyClient"/>, the party screen's adapter over <see cref="PartyService"/>:
    /// the snapshot mapping, the shared current party, and the failure mapping (refusal versus
    /// unreachable, cancellation untouched). The service runs over a scripted RPC seam that
    /// completes synchronously.
    /// </summary>
    public sealed class NakamaPartyClientTests
    {
        private const string Me = "user-a";
        private const string Other = "user-b";

        [Test]
        public void Create_ReturnsTheServerSnapshot_MembersInServerOrder()
        {
            var client = Client(new ScriptedRpc().Then(Reply("p1", Other, Other, Me)));

            var snapshot = client.CreateAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(snapshot.PartyId, Is.EqualTo("p1"));
            Assert.That(snapshot.LeaderId, Is.EqualTo(Other));
            Assert.That(snapshot.Members, Is.EqualTo(new[] { Other, Me }));
        }

        [Test]
        public void Current_IsTheServicesCurrentParty()
        {
            var service = new PartyService(new ScriptedRpc().Then(Reply("p1", Me, Me)));
            var client = new NakamaPartyClient(service);
            Assert.That(client.Current, Is.Null, "the control: no party before a call");

            service.CreateAsync().GetAwaiter().GetResult();

            Assert.That(client.Current.HasValue, Is.True);
            Assert.That(client.Current.Value.PartyId, Is.EqualTo("p1"));
        }

        [Test]
        public void UserId_IsTheServicesUserId()
        {
            var client = Client(new ScriptedRpc { UserId = Me });

            Assert.That(client.UserId, Is.EqualTo(Me));
        }

        [Test]
        public void Changed_IsTheServicesEvent_AndUnsubscribes()
        {
            var service = new PartyService(new ScriptedRpc().Then(Reply("p1", Me, Me)).Then("{}"));
            var client = new NakamaPartyClient(service);
            var changes = 0;
            Action handler = () => changes++;
            client.Changed += handler;

            service.CreateAsync().GetAwaiter().GetResult();
            client.Changed -= handler;
            service.LeaveAsync().GetAwaiter().GetResult();

            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void Leave_ClearsCurrent()
        {
            var client = Client(new ScriptedRpc().Then(Reply("p1", Me, Me)).Then("{}"));
            client.CreateAsync(CancellationToken.None).GetAwaiter().GetResult();

            client.LeaveAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(client.Current, Is.Null);
        }

        [Test]
        public void Refusal_IsAPartyClientException_ThatIsRefused_WithTheServerMessage()
        {
            var refusal = new PartyException(
                "Nakama RPC 'party_join' was refused: party is full (HTTP 400, gRPC 9)", "party is full", 9);
            var client = Client(new ScriptedRpc().ThenThrow(refusal));

            var ex = Capture(() => client.JoinAsync("p1", CancellationToken.None));

            Assert.That(ex, Is.TypeOf<PartyClientException>());
            Assert.That(((PartyClientException)ex).Refused, Is.True);
            Assert.That(((PartyClientException)ex).ServerMessage, Is.EqualTo("party is full"), "only the server's text is for the player");
            Assert.That(ex.Message, Is.EqualTo(refusal.Message), "the diagnostic stays the message, for logs");
            Assert.That(ex.InnerException, Is.SameAs(refusal));
        }

        [Test]
        public void ClientDetectedRefusal_HasNoServerMessage()
        {
            var client = Client(new ScriptedRpc().ThenThrow(new PartyException("Nakama RPC 'party_get' returned no party_id", 9)));

            var ex = Capture(() => client.GetAsync("p1", CancellationToken.None));

            Assert.That(((PartyClientException)ex).Refused, Is.True);
            Assert.That(((PartyClientException)ex).ServerMessage, Is.Empty);
        }

        [Test]
        public void Unreachable_IsAPartyClientException_ThatIsNotRefused()
        {
            var failure = new InvalidOperationException("Nakama unreachable");
            var client = Client(new ScriptedRpc().ThenThrow(failure));

            var ex = Capture(() => client.CreateAsync(CancellationToken.None));

            Assert.That(ex, Is.TypeOf<PartyClientException>());
            Assert.That(((PartyClientException)ex).Refused, Is.False);
            Assert.That(ex.InnerException, Is.SameAs(failure));
        }

        [Test]
        public void EveryCall_MapsARefusal()
        {
            var calls = new Func<NakamaPartyClient, UniTask>[]
            {
                c => c.CreateAsync(CancellationToken.None),
                c => c.JoinAsync("p1", CancellationToken.None),
                c => c.GetAsync("p1", CancellationToken.None),
                c => c.LeaveAsync(CancellationToken.None),
            };

            foreach (var call in calls)
            {
                var client = Client(new ScriptedRpc().ThenThrow(new PartyException("no")));
                var ex = Capture(() => call(client));
                Assert.That(ex, Is.TypeOf<PartyClientException>());
                Assert.That(((PartyClientException)ex).Refused, Is.True);
            }
        }

        [Test]
        public void EveryCall_MapsAnUnreachableServer()
        {
            var calls = new Func<NakamaPartyClient, UniTask>[]
            {
                c => c.CreateAsync(CancellationToken.None),
                c => c.JoinAsync("p1", CancellationToken.None),
                c => c.GetAsync("p1", CancellationToken.None),
                c => c.LeaveAsync(CancellationToken.None),
            };

            foreach (var call in calls)
            {
                var client = Client(new ScriptedRpc().ThenThrow(new InvalidOperationException("down")));
                var ex = Capture(() => call(client));
                Assert.That(ex, Is.TypeOf<PartyClientException>());
                Assert.That(((PartyClientException)ex).Refused, Is.False);
            }
        }

        [Test]
        public void Cancellation_PassesThroughUnchanged()
        {
            var client = Client(new ScriptedRpc().ThenThrow(new OperationCanceledException()));

            var ex = Capture(() => client.CreateAsync(CancellationToken.None));

            Assert.That(ex, Is.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void NullService_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new NakamaPartyClient(null));
        }

        private static NakamaPartyClient Client(ScriptedRpc rpc) => new NakamaPartyClient(new PartyService(rpc));

        private static string Reply(string partyId, string leaderId, params string[] members)
        {
            var list = new List<string>();
            foreach (var m in members) list.Add("\"" + m + "\"");
            return "{\"party_id\":\"" + partyId + "\",\"leader_id\":\"" + leaderId + "\",\"members\":[" +
                   string.Join(",", list) + "]}";
        }

        private static Exception Capture(Func<UniTask> call)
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

        /// <summary>Answers each call from a script, synchronously.</summary>
        private sealed class ScriptedRpc : IPartyRpc
        {
            private readonly Queue<Func<UniTask<string>>> script = new Queue<Func<UniTask<string>>>();

            public string UserId { get; set; }

            public ScriptedRpc Then(string reply)
            {
                this.script.Enqueue(() => UniTask.FromResult(reply));
                return this;
            }

            public ScriptedRpc ThenThrow(Exception ex)
            {
                this.script.Enqueue(() => UniTask.FromException<string>(ex));
                return this;
            }

            public UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
            {
                if (this.script.Count == 0)
                {
                    throw new InvalidOperationException("unscripted party RPC: " + rpcId);
                }

                return this.script.Dequeue()();
            }
        }
    }
}
