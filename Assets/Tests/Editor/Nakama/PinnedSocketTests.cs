namespace Tests.Editor.Nakama
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Net;
    using System.Net.Security;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Reflection;
    using System.Security.Authentication;
    using System.Security.Cryptography;
    using System.Security.Cryptography.X509Certificates;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;
    using NUnit.Framework;
    using Scripts.Nakama;
    using Scripts.Nakama.Tls;

    /// <summary>
    /// Exercises social socket trust, production adapter selection and the real loopback
    /// TCP + TLS + WebSocket upgrade the adapter performs itself.
    /// The two static certificates have the same subject but different keys, matching the
    /// refusal pattern in <see cref="NakamaCertificatePinTests"/>. The loopback server's
    /// certificate is self-signed on purpose: the platform refuses it, so a successful
    /// handshake proves the pin, not the trust store, made the decision. The device rerun
    /// must separately establish Android IL2CPP behaviour; loopback covers the Editor runtime.
    /// </summary>
    public sealed class PinnedSocketTests
    {
        private const string PinnedBase64 =
            "MIIDDTCCAfWgAwIBAgIUPppBbkUYuRR3l1rNH9/gJWMYctIwDQYJKoZIhvcNAQEL" +
            "BQAwFjEUMBIGA1UEAwwLbmFrYW1hLnRlc3QwHhcNMjYwOTEzMDQ1NDI0WhcNMzYw" +
            "OTEwMDQ1NDI0WjAWMRQwEgYDVQQDDAtuYWthbWEudGVzdDCCASIwDQYJKoZIhvcN" +
            "AQEBBQADggEPADCCAQoCggEBANEzhsdzVOeU2q0AlpqYMg48SGPfwo7Cagx7rnLg" +
            "tmvoWewRs05mRBKv442N6+L0QROIt6XaDI8Gaj8ZUiwVsJrp+usrYNhnjvRXDYZA" +
            "dkUH2lDTloyLBzXluzJtyXOvA7wazc9ie5lK19oPmheteqmzLF7/t0OPjgfzQyzT" +
            "2JoP/qXpcqwh9crTd8JiTJ8R7IbBB6f0KulDyNu1G6YHE6jZxu10+ZDLgTnbEF2v" +
            "AxWQlGWhg9JrcW66ig8wC5GKNVvODcvI5069IIRNs3H1i2AZiEHwRvLcCDPzpQm6" +
            "5Btm7AWYZIeZVuSrdTd54n2wfCHKnrFUP1F6R4ZK5KVZiLUCAwEAAaNTMFEwHQYD" +
            "VR0OBBYEFOH53IqyAcdaMOaiyRW55M/I0orIMB8GA1UdIwQYMBaAFOH53IqyAcda" +
            "MOaiyRW55M/I0orIMA8GA1UdEwEB/wQFMAMBAf8wDQYJKoZIhvcNAQELBQADggEB" +
            "AGz1OgovrFQOQmTL1HKcEdRknjuMavB+ksgA8BBIba3Odr0fuuWbrbTkdaT7NtdH" +
            "/WXUYwG6UO3l2nlcoKtCOOkVzt6UpxhVGSIRXSY4cukStQbBoowziHHC+wEb9fwa" +
            "4axgT0NYlz5cCvHFZGfjxtpRXZmGHhaulTbvgH0YGiQy/5xGa05p/5unmDv3Jjg6" +
            "A9QpVCkVKYLFrZHNJ8MssezQm5GSdoWPqZo4RZdV/nE8dfEQsA7qCLYhx1p93Dzs" +
            "jXHKhvUH9gVdOx1P07VAlfmm/QGwoQSQjGDZbo/idiq/r1dn1sc0l3nqD5yxo4ty" +
            "RS8YJdRnVa0xA+jbDQ4VFt4=";

        private const string ImpostorBase64 =
            "MIIDDTCCAfWgAwIBAgIUZwj+V7bO7loc3uTaGGPAY1WZeJEwDQYJKoZIhvcNAQEL" +
            "BQAwFjEUMBIGA1UEAwwLbmFrYW1hLnRlc3QwHhcNMjYwOTEzMDQ1NDI1WhcNMzYw" +
            "OTEwMDQ1NDI1WjAWMRQwEgYDVQQDDAtuYWthbWEudGVzdDCCASIwDQYJKoZIhvcN" +
            "AQEBBQADggEPADCCAQoCggEBANqt2zFeDvwfwl9oRBSjc8+8fqfzHuF54AuCdFEl" +
            "XBAWf5XnIs8ZrSdTHR9gIm/xTCWfEZgpws2Nsr8I5bZ69AzIE6yGOkHMUvt15ZyA" +
            "BwKsOrePmm5T/nURP4+5htF2TbxfvZG28EAq+K8oHO6VbLCQrphqbuc8f6a3x1Ly" +
            "6cJiK3mv3tiPtZpkZgCZz9Ah1F50POdtnDuuzq0qjFHX2NbMAehwRaI3cMq0CPvm" +
            "YXfcPzjO0cvWFoTo+MQYDP7INYjzej1h9UECa4+1iY/qwxj947NlSLBSbi1d30UO" +
            "4k98zDM64jW6iczHXlDD31BimhhY0wryfBHVcCHXzzDhW60CAwEAAaNTMFEwHQYD" +
            "VR0OBBYEFONZYexfh1z4gAzY2r0JE++LinxJMB8GA1UdIwQYMBaAFONZYexfh1z4" +
            "gAzY2r0JE++LinxJMA8GA1UdEwEB/wQFMAMBAf8wDQYJKoZIhvcNAQELBQADggEB" +
            "AGleDzNi6/Z/+nFILllHXvQnbotabmF5LeDT+iU7cGa7OWuRbiaY/gSNgSYm+NrR" +
            "yPBHgBvIvwnnF4TJ2iZpDO4IOIhHHb/DTFvZyVcf32IAWAD1GrCKA2Xz59uknd3Y" +
            "gJMaX+pa6CGtQpUtWwMdYwoG0k+HeWUkZq73DwvfjRNkWNFBzibbcT/TfIUluGSE" +
            "UJDmidkl9Z1ZSWZREspcEPr+w1DEIGdHfsU1/fWHju+B7nXFPcmEVT2UY7gr1rXq" +
            "vGQEfyggDttTFd/stfO//Bs0bR13vs0pEr06Zam3JDxSuA/EgACRocZJLSh3sO+7" +
            "S1Hq6Lrs66D4j80pHuXpoeI=";

        // Generated solely for this in-process TLS server (CN=nakama.test, valid 2020-2040).
        // This public test fixture includes its private key; it is never a deployment key.
        private const string LoopbackPfxBase64 =
            "MIIJOgIBAzCCCPYGCSqGSIb3DQEHAaCCCOcEggjjMIII3zCCBZAGCSqGSIb3DQEHAaCCBYEEggV9MIIFeTCCBXUGCyqGSIb3DQEM" +
            "CgECoIIE7jCCBOowHAYKKoZIhvcNAQwBAzAOBAjN+0MWFeb3GgICB9AEggTIT6ukodxblzCwW8Hov79L1JGyzM/1l2H9mYcxkVNL" +
            "1RHC31xnP+5hEruHEPJa0l+1ZEGi4B06lanxDSwrGAay7zbB86Pxm8MhU+Ust4mHfbuO3X4em3u3jHJLGWalWIueB5mjVjnME4L2" +
            "VMTdTkTFnuuIWcdmxo6A+eKs3qbVqYJvnsjYqHxXAv1Wefzq63+Cb3WVxQqmzGMCSILKrKpMxSuSwlLGiSBZDNzMdh2fBYuHZcZw" +
            "czkIABE1icRIe8+AAJS1xIwaU8e+yGDEkDQOPC2YkVmyDMEg9BaWQiEBFJCv2EdLQCEB1k3au/vs7wW5nkeneCSv1PpPgTmzozL4" +
            "9ZxLTbMZZ0sowsBCwRZlb1zLpuC+W3POXK+SuXxoVxcz/XA0P5VFG9YTgsfPS/3VLjBH2sB8okQQE3IGgFeL2A+AdyIVvaWm+jUf" +
            "k0e6iq3VCBv+sPpr+uNwKgM6oLxY75Q7X8wplqD9/X6STa5+RnlI6zorrdPQp7hvqBvoOYLzlZFMuc/3Gu7BCSjCXEnDKOKQR/UC" +
            "USAF48I2C6bd94UNXeuzx6AYoI4Eu5EgI4cHhs4IeUt8YLs2O3Zjzvptz9T8b7MBI3cyznPlRHyPy/KapNtI043wSAe9+fh0qZvH" +
            "V6QZ7ogYW6Gw8mpgqHwL7++OW/OV1Glv88vMXA1xiyvAmFt2yWCkNJ9CZCv1UEgzEsAcLjNbJ1hyzymezTdzqAON2euCT9HoMb30" +
            "XYxnnCi1d0BZJ2GmL4M4Mazizq5O7u2jHgSi1fPExDHldFVRp0OQMiu3PJ7FFfTEuRnOKSqxLoFwOLF/SXMHds9JajC5eA0xU4ce" +
            "XIHlF/fo+oCKdyVuc+WsSoqTKZ8N5CDG/vjEpivt/k52qa2DPD6Je656AwudLUOmRVLT6fxvRzjd9/K5tV1OkW6OHzJXh0VckbJY" +
            "KRBwHXhvQhT4fguiT5wsGZ0q8sB0w07+IIGqq6kAmEN5bwqOMBt/ymB64ojBUIymRPLCOz2nZCKLsBl+V+QPWPDFy1xZvc7uvdtm" +
            "IHMBoubBX2Xz7zc5IE+oHcUgbu4fz+JepeoF/3y8RconBevumu13tK1yr8PPtrYu9nqQ0uNpwMbsM2p1LzlT6XgXEtj4zVrDtqHt" +
            "Tn9YFZrp4krA9EvCPsAjt3PD/H+DMnaTFWjpCJ18dLH7k9OcpiRqR6Fb8SRABZTdoomNVL5p+Fs5Bz+8z2RvbWCqwqmzcdCyXYv7" +
            "Y4Kzaz5zPR8s3pidUyomyjj+pg0+cT66kftA3Dlj+wrPLsg8+I8qfcDY9BDxe5teUQPkoTs0izZ9ukkeDWMWo1e2hV9Fir4+Q8g0" +
            "RLCBeJl3sF1Vt8rpKEkIKDBG0uwCysV4Xbzvp2NFGAOIsnM00AM8KLqtMBJHlS6Dzdq6jcLqu7Te2j+UaTCSMsXSXnS7yFaLRaEx" +
            "97gV1GEjm3SNXoaipZ3y53uI9f5GTA/AiRLEKcpXFya3mXilXvUyINkeDfy5vBPLb8XYxFA6D1yaos4L/A9gxQvc/TJG7V3PceU9" +
            "a4jjaYi2tvhI76UBcJovL1fVIR0AAL6V3pR5gcDpApYTDvj9gfQWnAboIC0huBW7NauZLCJoi8oYujscA7E5cDQa09IhMXQwEwYJ" +
            "KoZIhvcNAQkVMQYEBAEAAAAwXQYJKwYBBAGCNxEBMVAeTgBNAGkAYwByAG8AcwBvAGYAdAAgAFMAbwBmAHQAdwBhAHIAZQAgAEsA" +
            "ZQB5ACAAUwB0AG8AcgBhAGcAZQAgAFAAcgBvAHYAaQBkAGUAcjCCA0cGCSqGSIb3DQEHBqCCAzgwggM0AgEAMIIDLQYJKoZIhvcN" +
            "AQcBMBwGCiqGSIb3DQEMAQMwDgQI7/YRMmKQn7UCAgfQgIIDAFcx6oQiuxZBjUL05TTGsf2V/SbtB0qxBNUqSWBZcQuG1jsSsjd3" +
            "P3eBwuQYkyUxees1QzDJ+ZXMoxI/SSoQw+kszhXOc7eq1PopQ+aHMrcnrIIKQTdthqOqqdrInLfo8AKa3a8oa2ghitOZIVAxslKR" +
            "/ddlg4a/otBaJ4Tmf/N2TINOgNB+izNugqcoA/MWEiWRQzxpQwT0r2R12jFFKpl1rx8KrQ483Gw0Poz35Drn/KNIPZ9V+mMVh7GA" +
            "Q5kk2j/5ji92mweKCboN3PhITuqQQV/S8jj4vQdK1dqUZwLu3eATGpEh9FpkdcFJXzW5JAyHIfLYFJnid6M+HoQSyiNBjOnuV5di" +
            "kKt3m56lC/rXzTZfA+gnUnxG7vsQSd27GE/SGXEP90ckYupjwNA9tAiuKnBzZ9d0A25ERUdJVru/VrSQMjOWVi+qxdcvQMfjOd4N" +
            "lgAlaio2U5roWYxXiCSi/u82yydu6VZmMxBrKiiBZZYtpV7cjoPfjjENWkyyfnWJioKW1ngTiUr/NYI8z+P3vbiOfV1yIaj5mkmj" +
            "UP5GCgqeydSD2beyLqvftXhCg+gM09Viyq3SsgGzTPHrpInKKj7Jk+f9V5WlMnJrSATXxSqFtywy3nFGFs2Tdbb8IucHLWVd0+SE" +
            "kTsyRwpQvFIuYMKm2QKYBkgBYtY7ZxSaUvAnr1uCZXWY/rbeBHIFni4fNyVw3XE3rgGhSaPSp7TP7iRrVcXx5zqjSdpR+K9QeOkN" +
            "Tno+zXI2tmP/ayxT6z8vIxkfCK3jdwN2Ho2rjMKNA7eN/bMbxMNC9IzKUNPa67PgJ3sGHXNpw6Hs930SF7tZAyFwhY2gq/Rx2ULD" +
            "GSu5GZ/GsIXP2pKWEKpEf/JRVg8JWLQMqEQDtYWBXxyCYz9RRFgOrvx+eouRq75SOE6Tu/iRv+YmK8lPY3pxnxbqjjnUMRnl/MUy" +
            "NL+KPrCdqS4y4aAkEV2pMJvCS8dsShUB2GC5Ktw/23QNczDyHToKJgYsJ8FdCIEz6FF5nsHfpjA7MB8wBwYFKw4DAhoEFKzUKfU7" +
            "Ryxk8+25JRHVOHFsjfIABBStYG83PSxh/35kI1QY/p4R0aPdvQICB9A=";

        // Nakama carries the session token in the socket URI query. Every loopback URI holds
        // this marker so refusals can prove they never echo the URI.
        private const string QueryToken = "SECRET-session-token";

        private static byte[] PinnedDer => Convert.FromBase64String(PinnedBase64);
        private static byte[] ImpostorDer => Convert.FromBase64String(ImpostorBase64);

        [TestCase(SslPolicyErrors.None)]
        [TestCase(SslPolicyErrors.RemoteCertificateChainErrors)]
        [TestCase(SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch)]
        public void AcceptsOnlyThePinnedLeafEvenWhenPlatformTrustFails(SslPolicyErrors errors)
        {
            using var certificate = new X509Certificate(PinnedDer);

            Assert.IsTrue(PinnedSocketTrust.Accepts(PinnedDer, certificate, errors));
        }

        [TestCase(SslPolicyErrors.None)]
        [TestCase(SslPolicyErrors.RemoteCertificateChainErrors)]
        public void RefusesADifferentCertificateEvenWhenPlatformTrustSucceeds(SslPolicyErrors errors)
        {
            using var certificate = new X509Certificate(ImpostorDer);
            using var pinned = new X509Certificate(PinnedDer);
            Assert.AreEqual(pinned.Subject, certificate.Subject, "The impostor must have the same subject.");

            Assert.IsFalse(PinnedSocketTrust.Accepts(PinnedDer, certificate, errors));
        }

        [Test]
        public void RefusesANullCertificate()
        {
            Assert.IsFalse(PinnedSocketTrust.Accepts(PinnedDer, null, SslPolicyErrors.None));
        }

        [Test]
        public void RefusesAnEmptyCertificateHandle()
        {
            using var certificate = new X509Certificate();

            Assert.IsFalse(PinnedSocketTrust.Accepts(PinnedDer, certificate, SslPolicyErrors.None));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RefusesAnAbsentPin(bool empty)
        {
            using var certificate = new X509Certificate(PinnedDer);

            Assert.IsFalse(PinnedSocketTrust.Accepts(
                empty ? Array.Empty<byte>() : null, certificate, SslPolicyErrors.None));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConstructorRefusesAnAbsentPin(bool empty)
        {
            Assert.Throws<ArgumentException>(() => new PinnedSocketAdapter(empty ? Array.Empty<byte>() : null));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task ConnectValidatesTheLeafOnTheActualHandshakeSocket(bool pinMatches)
        {
            using var certificate = LoopbackCertificate();
            using var server = new LoopbackSocketServer(certificate);
            var adapter = new PinnedSocketAdapter(pinMatches ? certificate.RawData : PinnedDer);
            int connected = 0, closed = 0, errors = 0;
            var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            adapter.Connected += () => connected++;
            adapter.Closed += () => { Interlocked.Increment(ref closed); ended.TrySetResult(true); };
            adapter.ReceivedError += _ => Interlocked.Increment(ref errors);
            adapter.Received += bytes => received.TrySetResult(Encoding.UTF8.GetString(bytes.Array, bytes.Offset, bytes.Count));
            try
            {
                if (!pinMatches)
                {
                    var error = Assert.CatchAsync<Exception>(() => adapter.ConnectAsync(server.Uri, 5));
                    Assert.IsTrue(IsTlsRefusal(error),
                        "The impostor must be refused by the TLS handshake, not a timeout or upgrade: " +
                        error.GetType().FullName);
                    AssertOmitsToken(error);
                    Assert.IsNotNull(await Within(server.Completion));
                    Assert.IsFalse(server.Upgraded, "A rejected leaf must never reach the WebSocket upgrade.");
                    Assert.AreEqual(0, connected);
                    Assert.IsFalse(adapter.IsConnected);
                    Assert.IsFalse(adapter.IsConnecting);
                    return;
                }

                await adapter.ConnectAsync(server.Uri, 5);
                Assert.AreEqual(1, connected);
                Assert.IsTrue(adapter.IsConnected);
                Assert.IsFalse(adapter.IsConnecting);
                Assert.AreEqual("pin-verified", await Within(received.Task),
                    "Two text fragments must arrive as one complete message.");
                await adapter.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("from-client")),
                    true, CancellationToken.None);
                Assert.AreEqual("from-client", await Within(server.FromClient.Task));
                await adapter.CloseAsync();
                await Within(ended.Task);
                Assert.IsNull(await Within(server.Completion));
                Assert.AreEqual(1, closed);
                Assert.AreEqual(0, errors, "A normal local close must not report a receive error.");
                Assert.IsFalse(adapter.IsConnected);
                Assert.IsFalse(adapter.IsConnecting);
            }
            finally
            {
                await adapter.CloseAsync();
            }
        }

        [Test]
        public async Task PeerCloseRaisesClosedOnceAndTheSameAdapterCanReconnect()
        {
            using var certificate = LoopbackCertificate();
            var adapter = new PinnedSocketAdapter(certificate.RawData);
            int connected = 0, closed = 0, errors = 0;
            adapter.Connected += () => Interlocked.Increment(ref connected);
            adapter.ReceivedError += _ => Interlocked.Increment(ref errors);
            try
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    using var server = new LoopbackSocketServer(certificate, closeFromServer: true);
                    var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    Action onClosed = () => { Interlocked.Increment(ref closed); ended.TrySetResult(true); };
                    adapter.Closed += onClosed;
                    try
                    {
                        await adapter.ConnectAsync(server.Uri, 5);
                        await Within(ended.Task);
                        Assert.IsNull(await Within(server.Completion));
                        Assert.IsFalse(adapter.IsConnected);
                        Assert.IsFalse(adapter.IsConnecting);
                    }
                    finally
                    {
                        adapter.Closed -= onClosed;
                    }
                }

                Assert.AreEqual(2, connected, "A reconnect must use a fresh, still-pinned connection.");
                Assert.AreEqual(2, closed);
                Assert.AreEqual(0, errors, "A normal peer close must not report a receive error.");
            }
            finally
            {
                await adapter.CloseAsync();
            }
        }

        [Test]
        public async Task StalledConnectTimesOutAndTheSameAdapterCanReconnect()
        {
            using var certificate = LoopbackCertificate();
            using var stalled = new StalledSocketServer();
            var adapter = new PinnedSocketAdapter(certificate.RawData);
            var elapsed = Stopwatch.StartNew();
            var failure = ConnectionFailure(adapter.ConnectAsync(stalled.Uri, 1));
            try
            {
                await Within(stalled.Accepted.Task, 3);
                Assert.That(await Within(failure, 3), Is.TypeOf<TimeoutException>(),
                    "The adapter must enforce its deadline even if the runtime ignores cancellation.");
                Assert.That(elapsed.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)));
                Assert.IsFalse(adapter.IsConnected);
                Assert.IsFalse(adapter.IsConnecting);

                await AssertReconnectsAsync(adapter, certificate);
            }
            finally
            {
                await Within(adapter.CloseAsync(), 2);
            }
        }

        [Test]
        public async Task CloseDuringStalledConnectReturnsPromptlyAndTheSameAdapterCanReconnect()
        {
            using var certificate = LoopbackCertificate();
            using var stalled = new StalledSocketServer();
            var adapter = new PinnedSocketAdapter(certificate.RawData);
            var failure = ConnectionFailure(adapter.ConnectAsync(stalled.Uri, 30));
            try
            {
                await Within(stalled.Accepted.Task, 3);
                Assert.IsTrue(adapter.IsConnecting);
                var elapsed = Stopwatch.StartNew();
                await Within(adapter.CloseAsync(), 1);
                Assert.That(elapsed.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)));
                Assert.That(await Within(failure, 1), Is.InstanceOf<OperationCanceledException>(),
                    "Closing a handshake must cancel it without waiting for its 30-second deadline.");
                Assert.IsFalse(adapter.IsConnected);
                Assert.IsFalse(adapter.IsConnecting);

                await AssertReconnectsAsync(adapter, certificate);
            }
            finally
            {
                await Within(adapter.CloseAsync(), 2);
            }
        }

        [TestCase("ws")]
        [TestCase("http")]
        [TestCase("https")]
        public void NonWssUriIsRefusedBeforeAnyNetworkIo(string scheme)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var uri = new Uri(scheme + "://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port +
                    "/ws?token=" + QueryToken);
                var adapter = new PinnedSocketAdapter(PinnedDer);
                int connected = 0;
                adapter.Connected += () => connected++;

                var error = Assert.CatchAsync<ArgumentException>(() => adapter.ConnectAsync(uri, 5),
                    "Plaintext must never be accepted by the pinned adapter.");
                AssertOmitsToken(error);
                Thread.Sleep(200);
                Assert.IsFalse(listener.Pending(), "A refused scheme must not open a TCP connection.");
                Assert.AreEqual(0, connected);
                Assert.IsFalse(adapter.IsConnected);
                Assert.IsFalse(adapter.IsConnecting);
            }
            finally
            {
                listener.Stop();
            }
        }

        [TestCase(UpgradeReply.WrongAccept)]
        [TestCase(UpgradeReply.Forbidden)]
        [TestCase(UpgradeReply.MissingUpgradeHeader)]
        public async Task InvalidUpgradeResponseIsRefusedAndTheSameAdapterCanReconnect(UpgradeReply reply)
        {
            using var certificate = LoopbackCertificate();
            var adapter = new PinnedSocketAdapter(certificate.RawData);
            int connected = 0;
            adapter.Connected += () => connected++;
            try
            {
                using (var server = new LoopbackSocketServer(certificate, reply: reply))
                {
                    var error = Assert.CatchAsync<Exception>(() => adapter.ConnectAsync(server.Uri, 5));
                    Assert.That(error, Is.TypeOf<WebSocketException>(),
                        "The pinned TLS hop succeeded; only the upgrade check may refuse it.");
                    AssertOmitsToken(error);
                    Assert.IsTrue(server.Responded, "The server must have answered the upgrade request.");
                    Assert.IsNull(await Within(server.Completion),
                        "The handshake itself must have succeeded on the pinned leaf.");
                    Assert.AreEqual(0, connected);
                    Assert.IsFalse(adapter.IsConnected);
                    Assert.IsFalse(adapter.IsConnecting);
                }

                await AssertReconnectsAsync(adapter, certificate);
            }
            finally
            {
                await Within(adapter.CloseAsync(), 2);
            }
        }

        [Test]
        public void SessionSelectsThePinnedSocketAdapter()
        {
            using var session = new NakamaSessionService(
                new NakamaSettings { Scheme = "https", PinnedCertificate = PinnedDer }, new FakeNakamaHttp());

            Assert.That(SocketAdapter(session.NewSocket()), Is.TypeOf<PinnedSocketAdapter>());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SessionKeepsTheDefaultAdapterWithoutAPin(bool empty)
        {
            using var session = new NakamaSessionService(
                new NakamaSettings { PinnedCertificate = empty ? Array.Empty<byte>() : null }, new FakeNakamaHttp());

            Assert.That(SocketAdapter(session.NewSocket()), Is.TypeOf<WebSocketAdapter>());
        }

        [Test]
        public void SessionSnapshotsTheResolvedPinBeforeSettingsCanChange()
        {
            var originalPin = PinnedDer;
            var settings = new NakamaSettings { Scheme = "https", PinnedCertificate = originalPin };
            using var session = new NakamaSessionService(settings, new FakeNakamaHttp());
            originalPin[0] ^= 1;
            settings.PinnedCertificate = ImpostorDer;

            var adapter = SocketAdapter(session.NewSocket());
            Assert.That(adapter, Is.TypeOf<PinnedSocketAdapter>());
            var pinField = typeof(PinnedSocketAdapter).GetField("pin", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(pinField);
            var socketPin = (byte[])pinField.GetValue(adapter);
            CollectionAssert.AreEqual(PinnedDer, socketPin,
                "Social must retain the certificate selected when HTTP was configured.");
        }

        private static X509Certificate2 LoopbackCertificate() => new X509Certificate2(
            Convert.FromBase64String(LoopbackPfxBase64), "test-only", X509KeyStorageFlags.Exportable);

        private static bool IsTlsRefusal(Exception error)
        {
            // Mono reports a refused handshake as AuthenticationException wrapping UnityTls's
            // Mono.Security.Interface.TlsException (not referenceable from tests); accept
            // either anywhere in the chain, and nothing that is merely a timeout or upgrade.
            for (var current = error; current != null; current = current.InnerException)
            {
                if (current is AuthenticationException ||
                    current.GetType().FullName == "Mono.Security.Interface.TlsException")
                    return true;
            }
            return false;
        }

        private static void AssertOmitsToken(Exception error)
        {
            StringAssert.DoesNotContain(QueryToken, error.ToString(),
                "The URI query carries the session token and must never reach an exception.");
        }

        private static async Task AssertReconnectsAsync(PinnedSocketAdapter adapter, X509Certificate2 certificate)
        {
            using var server = new LoopbackSocketServer(certificate);
            await Within(adapter.ConnectAsync(server.Uri, 5), 7);
            Assert.IsTrue(adapter.IsConnected, "The failed connection must not block a fresh handshake.");
            Assert.IsFalse(adapter.IsConnecting);
            Assert.IsTrue(server.Upgraded);
            await Within(adapter.CloseAsync(), 3);
            Assert.IsNull(await Within(server.Completion, 3));
        }

        private static async Task<Exception> ConnectionFailure(Task connecting)
        {
            try
            {
                await connecting.ConfigureAwait(false);
                return null;
            }
            catch (Exception error)
            {
                return error;
            }
        }

        private static async Task<T> Within<T>(Task<T> task, int timeoutSeconds = 15)
        {
            await Within((Task)task, timeoutSeconds);
            return await task;
        }

        private static async Task Within(Task task, int timeoutSeconds = 15)
        {
            Assert.That(await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))), Is.SameAs(task),
                "The loopback operation did not finish before its deadline.");
            await task;
        }

        private sealed class StalledSocketServer : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly TaskCompletionSource<bool> stopped =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public readonly TaskCompletionSource<bool> Accepted =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Uri Uri { get; }

            public StalledSocketServer()
            {
                this.listener.Start();
                // wss: TCP is accepted, TLS is never answered, so the stall is in the handshake.
                this.Uri = new Uri("wss://127.0.0.1:" + ((IPEndPoint)this.listener.LocalEndpoint).Port +
                    "/ws?token=" + QueryToken);
                _ = this.RunAsync();
            }

            private async Task RunAsync()
            {
                try
                {
                    using var client = await this.listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    this.Accepted.TrySetResult(true);
                    // Hold TCP open without answering the TLS ClientHello, even if the
                    // adapter abandons it and connects to a different loopback server.
                    await this.stopped.Task.ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    if (!this.stopped.Task.IsCompleted) this.Accepted.TrySetException(error);
                }
            }

            public void Dispose()
            {
                this.stopped.TrySetResult(true);
                this.listener.Stop();
            }
        }

        public enum UpgradeReply
        {
            Valid,
            WrongAccept,
            Forbidden,
            MissingUpgradeHeader,
        }

        private sealed class LoopbackSocketServer : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly CancellationTokenSource deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            private readonly CancellationToken canceller;
            private readonly X509Certificate2 certificate;
            private readonly bool closeFromServer;
            private readonly UpgradeReply reply;
            public readonly TaskCompletionSource<string> FromClient =
                new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Uri Uri { get; }
            public Task<Exception> Completion { get; }
            /// <summary>The server sent a valid 101 and switched to WebSocket framing.</summary>
            public bool Upgraded { get; private set; }
            /// <summary>The server read an upgrade request and wrote its configured reply.</summary>
            public bool Responded { get; private set; }

            public LoopbackSocketServer(X509Certificate2 certificate, bool closeFromServer = false,
                UpgradeReply reply = UpgradeReply.Valid)
            {
                this.certificate = certificate;
                this.closeFromServer = closeFromServer;
                this.reply = reply;
                this.canceller = this.deadline.Token;
                this.listener.Start();
                this.Uri = new Uri("wss://127.0.0.1:" + ((IPEndPoint)this.listener.LocalEndpoint).Port +
                    "/ws?token=" + QueryToken);
                this.canceller.Register(this.listener.Stop);
                this.Completion = Task.Run(this.RunAsync);
            }

            private async Task<Exception> RunAsync()
            {
                try
                {
                    using var client = await this.listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    using var cancellation = this.canceller.Register(client.Dispose);
                    using var stream = new SslStream(client.GetStream(), false);
                    await stream.AuthenticateAsServerAsync(this.certificate, false, SslProtocols.Tls12, false)
                        .ConfigureAwait(false);
                    await this.UpgradeAsync(stream).ConfigureAwait(false);
                    if (this.reply != UpgradeReply.Valid)
                    {
                        // The client must refuse this reply and drop the connection; an abrupt
                        // TCP close without TLS close_notify surfaces as IOException.
                        var drain = new byte[256];
                        try
                        {
                            while (await stream.ReadAsync(drain, 0, drain.Length, this.canceller)
                                .ConfigureAwait(false) > 0)
                            {
                            }
                        }
                        catch (IOException) when (!this.canceller.IsCancellationRequested)
                        {
                        }
                        return null;
                    }

                    this.Upgraded = true;
                    using var socket = WebSocket.CreateFromStream(stream, true, null, TimeSpan.FromSeconds(30));
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("pin-")),
                        WebSocketMessageType.Text, false, this.canceller).ConfigureAwait(false);
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("verified")),
                        WebSocketMessageType.Text, true, this.canceller).ConfigureAwait(false);
                    if (this.closeFromServer)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, this.canceller)
                            .ConfigureAwait(false);
                        return null;
                    }

                    var buffer = new byte[1024];
                    using var message = new MemoryStream();
                    while (true)
                    {
                        var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), this.canceller)
                            .ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty,
                                this.canceller).ConfigureAwait(false);
                            return null;
                        }

                        message.Write(buffer, 0, result.Count);
                        if (!result.EndOfMessage) continue;
                        this.FromClient.TrySetResult(Encoding.UTF8.GetString(message.ToArray()));
                        message.SetLength(0);
                        message.Position = 0;
                    }
                }
                catch (Exception error)
                {
                    return error;
                }
            }

            private async Task UpgradeAsync(SslStream stream)
            {
                var buffer = new byte[8192];
                int count = 0;
                while (true)
                {
                    if (count == buffer.Length) throw new InvalidDataException("Oversized WebSocket upgrade.");
                    int read = await stream.ReadAsync(buffer, count, 1, this.canceller).ConfigureAwait(false);
                    if (read == 0) throw new EndOfStreamException("TLS ended before the WebSocket upgrade.");
                    count += read;
                    if (count >= 4 && buffer[count - 4] == '\r' && buffer[count - 3] == '\n' &&
                        buffer[count - 2] == '\r' && buffer[count - 1] == '\n') break;
                }

                string key = null;
                foreach (string line in Encoding.ASCII.GetString(buffer, 0, count).Split(new[] { "\r\n" },
                    StringSplitOptions.None))
                {
                    const string header = "Sec-WebSocket-Key:";
                    if (line.StartsWith(header, StringComparison.OrdinalIgnoreCase))
                        key = line.Substring(header.Length).Trim();
                }
                if (string.IsNullOrEmpty(key)) throw new InvalidDataException("Missing WebSocket upgrade key.");
                using var sha1 = SHA1.Create();
                string accept = Convert.ToBase64String(sha1.ComputeHash(
                    Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                if (this.reply == UpgradeReply.WrongAccept)
                    accept = Convert.ToBase64String(sha1.ComputeHash(Encoding.ASCII.GetBytes(key)));
                string text;
                switch (this.reply)
                {
                    case UpgradeReply.Forbidden:
                        // Echo the request token the way a careless proxy might; the client
                        // must still not repeat it.
                        text = "HTTP/1.1 403 Forbidden " + QueryToken + "\r\nContent-Length: 0\r\n\r\n";
                        break;
                    case UpgradeReply.MissingUpgradeHeader:
                        text = "HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\n" +
                            "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
                        break;
                    default:
                        text = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\n" +
                            "Connection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
                        break;
                }

                byte[] response = Encoding.ASCII.GetBytes(text);
                // Set before writing: the client may refuse the reply before this write's
                // continuation runs.
                this.Responded = true;
                await stream.WriteAsync(response, 0, response.Length, this.canceller).ConfigureAwait(false);
            }

            public void Dispose()
            {
                this.deadline.Cancel();
                this.listener.Stop();
                this.deadline.Dispose();
                // RunAsync disposes the accepted client, TLS stream and WebSocket.
            }
        }

        private static ISocketAdapter SocketAdapter(ISocket socket)
        {
            // The SDK exposes no adapter property. Inspect its field rather than add a
            // production pin accessor solely for tests; creating a socket never connects it.
            var field = typeof(global::Nakama.Socket).GetField("_adapter", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "Update this helper if the Nakama SDK changes its adapter field.");
            return (ISocketAdapter)field.GetValue(socket);
        }
    }
}
