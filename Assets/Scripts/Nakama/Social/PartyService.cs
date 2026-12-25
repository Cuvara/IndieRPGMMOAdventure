using System;
using System.Collections.Generic;
using System.Threading;
using Cuvara.Netcode.Json;
using Cysharp.Threading.Tasks;
using Nakama;

namespace Scripts.Nakama.Social
{
    /// <summary>
    /// A party, as the Nakama <c>social</c> module reports it.
    /// </summary>
    public readonly struct PartyInfo
    {
        public PartyInfo(string partyId, string leaderId, IReadOnlyList<string> members)
        {
            PartyId = partyId;
            LeaderId = leaderId;
            Members = members ?? Array.Empty<string>();
        }

        public string PartyId { get; }

        /// <summary>Always one of <see cref="Members"/>; the server holds that invariant.</summary>
        public string LeaderId { get; }

        public IReadOnlyList<string> Members { get; }

        /// <summary>Whether this party has room for another member.</summary>
        public bool HasRoom => Members.Count < PartyService.MaxMembers;

        public bool Contains(string userId)
        {
            for (var i = 0; i < Members.Count; i++)
            {
                if (Members[i] == userId) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="other"/> carries the same id, leader and members in the same
        /// order. Member order is meaningful: the server transfers leadership to the
        /// longest-standing member, which is the first one.
        /// </summary>
        public bool SameAs(PartyInfo other)
        {
            if (PartyId != other.PartyId || LeaderId != other.LeaderId) return false;
            if (Members.Count != other.Members.Count) return false;
            for (var i = 0; i < Members.Count; i++)
            {
                if (Members[i] != other.Members[i]) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Thrown when the party RPC refused the request. Distinguish this from a transport
    /// failure: this one means the server answered and said no.
    /// </summary>
    /// <remarks>
    /// <see cref="Exception.Message"/> is a diagnostic for logs (RPC name, HTTP and gRPC
    /// status). <see cref="ServerMessage"/> is the server's own text and the only part that
    /// may reach a player.
    /// </remarks>
    public sealed class PartyException : Exception
    {
        public PartyException(string message, Exception inner = null) : this(message, -1, inner) { }

        public PartyException(string message, int grpcStatusCode, Exception inner = null)
            : this(message, null, grpcStatusCode, inner)
        {
        }

        /// <param name="message">The diagnostic, for logs.</param>
        /// <param name="serverMessage">The server's own refusal text; null or empty when the refusal was detected on the client.</param>
        /// <param name="grpcStatusCode">See <see cref="GrpcStatusCode"/>.</param>
        /// <param name="inner">The underlying failure.</param>
        public PartyException(string message, string serverMessage, int grpcStatusCode, Exception inner = null)
            : base(message, inner)
        {
            ServerMessage = serverMessage ?? string.Empty;
            GrpcStatusCode = grpcStatusCode;
        }

        /// <summary>
        /// The server's own refusal text ("party is full"), without RPC name or status codes;
        /// empty when the refusal was detected on the client, such as a reply that is not JSON.
        /// </summary>
        public string ServerMessage { get; }

        /// <summary>
        /// The gRPC status code the server answered with (for example 9 FAILED_PRECONDITION for
        /// "party is full", 10 ABORTED for contention that is worth retrying), or -1 when the
        /// refusal was detected on the client, such as a reply that is not JSON.
        /// </summary>
        public int GrpcStatusCode { get; }
    }

    /// <summary>
    /// The RPC seam <see cref="PartyService"/> calls through. Production uses
    /// <see cref="NakamaPartyRpc"/>; tests supply a fake that records each call.
    /// </summary>
    /// <remarks>
    /// The error contract every implementation must keep, because <see cref="PartyService"/>
    /// passes exceptions through untouched:
    /// <list type="bullet">
    /// <item><see cref="PartyException"/> — the server answered and refused.</item>
    /// <item><see cref="InvalidOperationException"/> — no session, or the call never got an
    /// answer (transport failure, unreachable host).</item>
    /// <item><see cref="OperationCanceledException"/> — the caller cancelled.</item>
    /// </list>
    /// </remarks>
    public interface IPartyRpc
    {
        /// <summary>Calls <paramref name="rpcId"/> with a JSON <paramref name="payload"/> and returns the reply payload.</summary>
        UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct);

        /// <summary>The authenticated caller's Nakama user id, or null when not authenticated.</summary>
        string UserId { get; }
    }

    /// <summary>
    /// <see cref="IPartyRpc"/> over the current Nakama session of a <see cref="NakamaSessionService"/>.
    /// </summary>
    public sealed class NakamaPartyRpc : IPartyRpc
    {
        readonly NakamaSessionService _nakama;

        public NakamaPartyRpc(NakamaSessionService nakama)
        {
            _nakama = nakama ?? throw new ArgumentNullException(nameof(nakama));
        }

        public string UserId => _nakama.Session?.UserId;

        public async UniTask<string> CallAsync(string rpcId, string payload, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            ISession session = _nakama.Session;
            if (session == null)
            {
                throw new InvalidOperationException(
                    $"no Nakama session; authenticate before calling '{rpcId}'.");
            }

            IApiRpc result;
            try
            {
                result = await _nakama.Client.RpcAsync(session, rpcId, payload, canceller: ct);
            }
            catch (OperationCanceledException)
            {
                // A cancel is a cancel, not a refusal by the server.
                throw;
            }
            catch (ApiResponseException ex) when (IsServerAnswer(ex))
            {
                // The server answered and said no ("party is full", "already in a party", ...).
                // Reported as a refusal so a caller does not retry a game rule as an outage.
                throw new PartyException(
                    $"Nakama RPC '{rpcId}' was refused: {ex.Message} " +
                    $"(HTTP {ex.StatusCode}, gRPC {ex.GrpcStatusCode})",
                    ex.Message, ex.GrpcStatusCode, ex);
            }
            catch (Exception ex)
            {
                // Deliberately NOT a PartyException: the server may never have seen this. A
                // caller that cannot tell "the party is full" from "Nakama is unreachable"
                // will either retry a refusal forever or report an outage as a game rule.
                throw new InvalidOperationException(
                    $"Nakama RPC '{rpcId}' failed. Verify the social module is registered on the " +
                    $"Nakama server. Cause: {ex.Message}", ex);
            }

            return result?.Payload;
        }

        /// <summary>
        /// Whether <paramref name="ex"/> is a game-rule refusal: a 4xx reply other than 401,
        /// 408 and 429, i.e. Nakama itself answered and said no.
        /// </summary>
        /// <remarks>
        /// <para>Both Unity adapters (the stock one and <c>PinnedHttpAdapter</c>) raise
        /// <see cref="ApiResponseException"/> for a network error too, built from the error
        /// text alone, which leaves <see cref="ApiResponseException.StatusCode"/> at -1. A 5xx
        /// is not counted as an answer either: a proxy in front of Nakama produces one without
        /// Nakama having seen the call, and it is the retryable kind.</para>
        /// <para>Three 4xx codes are not refusals either. 401 is an expired or rejected session,
        /// 408 a request timeout and 429 a rate limit: none says anything about the party, and
        /// all three are worth retrying (after a re-authentication for 401), so they stay
        /// <see cref="InvalidOperationException"/>.</para>
        /// </remarks>
        static bool IsServerAnswer(ApiResponseException ex) =>
            ex.StatusCode >= 400 && ex.StatusCode < 500
            && ex.StatusCode != 401 && ex.StatusCode != 408 && ex.StatusCode != 429;
    }

    /// <summary>
    /// The client half of the party API (roadmap C2): four RPCs on the Nakama
    /// <c>social</c> module.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Parties live in Nakama, not in the gateway.</b> The gateway asks Nakama whether a
    /// player is really in the party they named, once, before it allocates a dungeon instance
    /// (ADR-26 decision 3) — so the party id this class returns is the one to hand to
    /// <c>NetworkClient.ConnectToDungeonAsync</c>, and a party this client has not actually
    /// joined will be refused there rather than here.
    /// </para>
    /// <para>
    /// <b>Storage RPCs, not Nakama's realtime Party API.</b> This client has no Nakama socket —
    /// its two realtime connections go to the gateway and the game server (ADR-3) — and
    /// realtime party state cannot answer a server-to-server question, which is the one thing
    /// the gateway needs.
    /// </para>
    /// <para>
    /// <b>A player is in at most one party.</b> Joining while already in a different party
    /// fails rather than silently moving the caller; re-joining the party you are already in
    /// succeeds, so a client retrying after a timeout is not told it is already in a party
    /// about the party it just asked for.
    /// </para>
    /// <para>
    /// <b>One instance per process.</b> It is a container singleton, so a party created by the
    /// session flow (<c>-cuvara-party-*</c> flags) is the <see cref="Current"/> party a screen
    /// shows.
    /// </para>
    /// </remarks>
    public sealed class PartyService
    {
        /// <summary>
        /// The server's cap, mirrored here only so a UI can render "3/4" before a refusal.
        /// The **server** enforces it under a version check; this constant is a label, and a
        /// client that ignored it would still be refused.
        /// </summary>
        public const int MaxMembers = 4;

        // The nakama-rpc contract: backend/nakama/social/party.go registers these names.
        const string CreateRpc = "party_create";
        const string JoinRpc = "party_join";
        const string LeaveRpc = "party_leave";
        const string GetRpc = "party_get";

        readonly IPartyRpc _rpc;
        PartyInfo? _current;

        /// <remarks>
        /// <c>[Inject]</c> is load-bearing: with two public constructors VContainer takes the one
        /// with the most parameters, and <see cref="IPartyRpc"/> is not registered.
        /// </remarks>
        [VContainer.Inject]
        public PartyService(NakamaSessionService nakama)
            : this(new NakamaPartyRpc(nakama))
        {
        }

        /// <param name="rpc">The RPC seam; tests pass a fake.</param>
        public PartyService(IPartyRpc rpc)
        {
            _rpc = rpc ?? throw new ArgumentNullException(nameof(rpc));
        }

        /// <summary>
        /// The party this client is in, as last reported by a call through this service, or
        /// null when it is in none (or has not asked yet).
        /// </summary>
        /// <remarks>
        /// A local view, not a subscription: another member joining or leaving shows here only
        /// after the next <see cref="GetAsync"/> of this party.
        /// </remarks>
        public PartyInfo? Current => _current;

        /// <summary>The authenticated caller's Nakama user id, or null when not authenticated.</summary>
        public string UserId => _rpc.UserId;

        /// <summary>Raised when <see cref="Current"/> changes value, and only then.</summary>
        public event Action Changed;

        /// <summary>Creates a party with the caller as its leader and only member.</summary>
        public async UniTask<PartyInfo> CreateAsync(CancellationToken ct = default)
        {
            var info = await CallAsync(CreateRpc, "{}", ct);
            SetCurrent(info);
            return info;
        }

        /// <summary>
        /// Joins <paramref name="partyId"/>. Fails if the party is full, gone, or if the
        /// caller is already in a different one.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// <paramref name="partyId"/> is empty. Thrown synchronously; nothing is sent.
        /// </exception>
        public UniTask<PartyInfo> JoinAsync(string partyId, CancellationToken ct = default)
        {
            RequirePartyId(partyId);
            return JoinCoreAsync(partyId, ct);
        }

        /// <summary>
        /// Leaves the caller's current party. If they were its leader, leadership transfers;
        /// if they were its last member, the party is deleted.
        /// </summary>
        /// <remarks>
        /// This does NOT leave a dungeon. A party that is inside an instance leaves it with a
        /// map transfer; dropping the party while still in the instance would leave the player
        /// on a server allocated to a party they are no longer in.
        /// </remarks>
        public async UniTask LeaveAsync(CancellationToken ct = default)
        {
            await RpcAsync(LeaveRpc, "{}", ct);
            SetCurrent(null);
        }

        /// <summary>
        /// Reads a party's leader and members. Updates <see cref="Current"/> when it is the
        /// current party, or when there is none and the caller is a member of this one.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// <paramref name="partyId"/> is empty. Thrown synchronously; nothing is sent.
        /// </exception>
        public UniTask<PartyInfo> GetAsync(string partyId, CancellationToken ct = default)
        {
            RequirePartyId(partyId);
            return GetCoreAsync(partyId, ct);
        }

        // ---- plumbing ------------------------------------------------------------------

        async UniTask<PartyInfo> JoinCoreAsync(string partyId, CancellationToken ct)
        {
            var info = await CallAsync(JoinRpc, Payload(partyId), ct);
            SetCurrent(info);
            return info;
        }

        async UniTask<PartyInfo> GetCoreAsync(string partyId, CancellationToken ct)
        {
            var info = await CallAsync(GetRpc, Payload(partyId), ct);
            var current = _current;
            if (current.HasValue
                    ? current.Value.PartyId == info.PartyId
                    : IsCaller(info))
            {
                SetCurrent(info);
            }
            return info;
        }

        bool IsCaller(PartyInfo info)
        {
            var userId = _rpc.UserId;
            return !string.IsNullOrEmpty(userId) && info.Contains(userId);
        }

        void SetCurrent(PartyInfo? next)
        {
            var previous = _current;
            if (previous.HasValue == next.HasValue
                && (!next.HasValue || previous.Value.SameAs(next.Value)))
            {
                return;
            }
            _current = next;
            Changed?.Invoke();
        }

        static void RequirePartyId(string partyId)
        {
            if (string.IsNullOrEmpty(partyId))
            {
                throw new ArgumentException("party id must not be empty", nameof(partyId));
            }
        }

        // Hand-built rather than a serializer: one field, and the id is server-generated hex,
        // so there is nothing here that needs escaping.
        static string Payload(string partyId) => "{\"party_id\":\"" + partyId + "\"}";

        async UniTask<PartyInfo> CallAsync(string rpc, string payload, CancellationToken ct)
        {
            string json = await RpcAsync(rpc, payload, ct);

            JsonValue root;
            try
            {
                root = JsonParser.Parse(json);
            }
            catch (Exception ex)
            {
                throw new PartyException($"Nakama RPC '{rpc}' returned a payload that is not JSON: {json}", ex);
            }

            string partyId = root.GetString("party_id");
            if (string.IsNullOrEmpty(partyId))
            {
                throw new PartyException($"Nakama RPC '{rpc}' returned no party_id: {json}");
            }

            // leader_id, not leader. Verified against backend/nakama/social/party.go rather
            // than assumed -- every other field in that module is <thing>_id.
            string leaderId = root.GetString("leader_id");

            var raw = root.GetArray("members");
            var members = new List<string>(raw.Count);
            for (var i = 0; i < raw.Count; i++)
            {
                string id = raw[i].AsString();
                if (!string.IsNullOrEmpty(id)) members.Add(id);
            }

            return new PartyInfo(partyId, leaderId, members);
        }

        async UniTask<string> RpcAsync(string rpc, string payload, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            string json = await _rpc.CallAsync(rpc, payload, ct);
            if (string.IsNullOrEmpty(json))
            {
                throw new PartyException($"Nakama RPC '{rpc}' returned an empty payload.");
            }
            return json;
        }
    }
}
