using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using Nakama;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Social;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.Editor.Party
{
    /// <summary>
    /// <see cref="PartyService"/> against a live Nakama: the cloud test stack. Opt-in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Skipped unless the environment names a Nakama.</b> The host, port and server key are
    /// read from <c>CUVARA_CLOUDTEST_NAKAMA_HOST</c>, <c>CUVARA_CLOUDTEST_NAKAMA_PORT</c> and
    /// <c>CUVARA_CLOUDTEST_NAKAMA_KEY</c> (plus the optional <c>CUVARA_CLOUDTEST_NAKAMA_SCHEME</c>,
    /// default <c>http</c>) and from nowhere else, so no tracked file names a host, an address or
    /// a key. With any of the three missing every test here reports Ignored and nothing touches
    /// the network, which is how CI and the normal suite run it.
    /// </para>
    /// <para>
    /// The key is never logged or asserted on. Each run makes two fresh device accounts with
    /// random device ids, so runs never share a party, and both accounts leave whatever party
    /// they ended up in on the way out.
    /// </para>
    /// <para>
    /// The HTTP transport is the Nakama SDK's <c>HttpRequestAdapter</c>, not the Unity one:
    /// <c>UnityWebRequestAdapter</c> drives its requests from a MonoBehaviour coroutine, and
    /// coroutines do not run in EditMode.
    /// </para>
    /// </remarks>
    [Category("CloudTest")]
    public sealed class PartyServiceCloudTests
    {
        const string HostVar = "CUVARA_CLOUDTEST_NAKAMA_HOST";
        const string PortVar = "CUVARA_CLOUDTEST_NAKAMA_PORT";
        const string KeyVar = "CUVARA_CLOUDTEST_NAKAMA_KEY";
        const string SchemeVar = "CUVARA_CLOUDTEST_NAKAMA_SCHEME";

        const string AuthTokenKey = "nakama.auth_token";
        const string RefreshTokenKey = "nakama.refresh_token";

        static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);

        NakamaSettings settings;
        string savedAuthToken;
        string savedRefreshToken;

        [SetUp]
        public void ReadEnvironment()
        {
            var host = Environment.GetEnvironmentVariable(HostVar);
            var port = Environment.GetEnvironmentVariable(PortVar);
            var key = Environment.GetEnvironmentVariable(KeyVar);
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(port) || string.IsNullOrWhiteSpace(key))
            {
                Assert.Ignore(
                    $"Cloud test: set {HostVar}, {PortVar} and {KeyVar} (optional {SchemeVar}, default http) " +
                    "to run it against a live Nakama.");
            }

            if (!int.TryParse(port.Trim(), out var portNumber) || portNumber <= 0 || portNumber > 65535)
            {
                Assert.Fail($"{PortVar} is not a TCP port number.");
            }

            var scheme = Environment.GetEnvironmentVariable(SchemeVar);
            this.settings = new NakamaSettings
            {
                Scheme = string.IsNullOrWhiteSpace(scheme) ? "http" : scheme.Trim(),
                Host = host.Trim(),
                Port = portNumber,
                ServerKey = key.Trim(),
            };

            // AuthenticateDeviceAsync persists the session; keep the developer's own login.
            this.savedAuthToken = PlayerPrefs.GetString(AuthTokenKey, null);
            this.savedRefreshToken = PlayerPrefs.GetString(RefreshTokenKey, null);
        }

        [TearDown]
        public void RestoreSessionPrefs()
        {
            if (this.settings == null) return; // ignored before anything was touched

            PlayerPrefs.DeleteKey(AuthTokenKey);
            PlayerPrefs.DeleteKey(RefreshTokenKey);
            if (!string.IsNullOrEmpty(this.savedAuthToken)) PlayerPrefs.SetString(AuthTokenKey, this.savedAuthToken);
            if (!string.IsNullOrEmpty(this.savedRefreshToken)) PlayerPrefs.SetString(RefreshTokenKey, this.savedRefreshToken);
            PlayerPrefs.Save();
            this.settings = null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TwoPlayers_CreateJoinGetLeave() => UniTask.ToCoroutine(async () =>
        {
            using (var cts = new CancellationTokenSource(Budget))
            using (var nakamaA = new NakamaSessionService(this.settings, HttpRequestAdapter.WithGzip()))
            using (var nakamaB = new NakamaSessionService(this.settings, HttpRequestAdapter.WithGzip()))
            {
                var ct = cts.Token;
                var sessionA = await nakamaA.AuthenticateDeviceAsync(NewDeviceId(), ct);
                var sessionB = await nakamaB.AuthenticateDeviceAsync(NewDeviceId(), ct);
                Assert.That(sessionA.UserId, Is.Not.EqualTo(sessionB.UserId), "two accounts, not one");

                var partyA = new PartyService(nakamaA);
                var partyB = new PartyService(nakamaB);
                Assert.That(partyA.UserId, Is.EqualTo(sessionA.UserId));

                try
                {
                    // A creates: leader and only member.
                    var created = await partyA.CreateAsync(ct);
                    Assert.That(created.PartyId, Is.Not.Empty);
                    Assert.That(created.LeaderId, Is.EqualTo(sessionA.UserId));
                    Assert.That(created.Members, Is.EqualTo(new[] { sessionA.UserId }));
                    Assert.That(partyA.Current.HasValue, Is.True);

                    // B joins by A's party id.
                    var joined = await partyB.JoinAsync(created.PartyId, ct);
                    Assert.That(joined.PartyId, Is.EqualTo(created.PartyId));
                    Assert.That(joined.Members, Is.EqualTo(new[] { sessionA.UserId, sessionB.UserId }));
                    Assert.That(partyB.Current.Value.PartyId, Is.EqualTo(created.PartyId));

                    // A reads the party: two members, A still leads, and A's Current follows.
                    var changes = 0;
                    partyA.Changed += () => changes++;
                    var read = await partyA.GetAsync(created.PartyId, ct);
                    Assert.That(read.Members.Count, Is.EqualTo(2));
                    Assert.That(read.LeaderId, Is.EqualTo(sessionA.UserId));
                    Assert.That(partyA.Current.Value.Members.Count, Is.EqualTo(2));
                    Assert.That(changes, Is.EqualTo(1));

                    // B leaves, then A leaves (the last member; the party is deleted).
                    await partyB.LeaveAsync(ct);
                    Assert.That(partyB.Current.HasValue, Is.False);
                    await partyA.LeaveAsync(ct);
                    Assert.That(partyA.Current.HasValue, Is.False);

                    // The party is gone: reading it is a refusal from the server, not a transport failure.
                    PartyException gone = null;
                    try
                    {
                        await partyA.GetAsync(created.PartyId, ct);
                    }
                    catch (PartyException ex)
                    {
                        gone = ex;
                    }
                    Assert.That(gone, Is.Not.Null, "party_get of a deleted party must be refused");
                }
                finally
                {
                    await LeaveQuietly(partyB);
                    await LeaveQuietly(partyA);
                }
            }
        });

        static string NewDeviceId() => "cloudtest-" + Guid.NewGuid().ToString("N");

        // Best effort: a failed assertion above must not leave a test account in a party.
        static async UniTask LeaveQuietly(PartyService party)
        {
            if (!party.Current.HasValue) return;
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    await party.LeaveAsync(cts.Token);
                }
            }
            catch (Exception)
            {
                // Already reported by the assertion that failed; the accounts are throwaway.
            }
        }
    }
}
