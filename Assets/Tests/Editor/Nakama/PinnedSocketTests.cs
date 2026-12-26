namespace Tests.Editor.Nakama
{
    using System;
    using System.Net.Security;
    using System.Reflection;
    using System.Security.Cryptography.X509Certificates;
    using global::Nakama;
    using NUnit.Framework;
    using Scripts.Nakama;
    using Scripts.Nakama.Tls;

    /// <summary>
    /// Exercises social socket trust and production adapter selection without a network.
    /// The two static certificates have the same subject but different keys, matching the
    /// refusal pattern in <see cref="NakamaCertificatePinTests"/>. The device rerun must
    /// separately establish that Unity's Mono/IL2CPP WebSocket invokes the TLS callback.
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

        private static ISocketAdapter SocketAdapter(ISocket socket)
        {
            // The SDK exposes no adapter property. Inspect its field rather than add a
            // production pin accessor solely for tests; creating a socket never connects it.
            var field = typeof(Socket).GetField("_adapter", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "Update this helper if the Nakama SDK changes its adapter field.");
            return (ISocketAdapter)field.GetValue(socket);
        }
    }
}
