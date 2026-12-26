namespace Tests.Editor
{
    using System;
    using System.IO;
    using System.Reflection;
    using System.Text;
    using System.Text.RegularExpressions;
    using NUnit.Framework;
    using Scripts.Session;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class BackendProfileTests
    {
        [TestCase("base", "backend.nakamaServerKey")]
        [TestCase("base", "backend.transportKey")]
        [TestCase("overlay", "backend.nakamaServerKey")]
        [TestCase("overlay", "backend.transportKey")]
        public void Compose_RejectsSecretKeysInJson(string source, string key)
        {
            string baseJson = source == "base"
                ? "{\"metadata\":{\"" + key + "\":\"json-secret\"}}"
                : "{\"metadata\":{}}";
            string overlayJson = source == "overlay"
                ? "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\",\"" + key + "\":\"json-secret\"}}"
                : "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\"}}";

            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                baseJson, overlayJson, name => null));
            StringAssert.Contains(key, error.Message);
            StringAssert.Contains("forbidden in JSON", error.Message);
        }

        [Test]
        public void Compose_TakesSecretsOnlyFromInjectedEnvironment()
        {
            const string baseJson = "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\"}}";
            const string overlayJson = "{\"metadata\":{\"backend.nakamaHost\":\"nakama.example.com\"}}";
            var requested = new System.Collections.Generic.List<string>();
            var profile = BackendProfileBaker.Compose(baseJson, overlayJson, name =>
            {
                requested.Add(name);
                if (name == "CUVARA_BUILD_NAKAMA_KEY") return "injected-nakama";
                if (name == "CUVARA_BUILD_TRANSPORT_KEY") return "injected-transport";
                return null;
            });

            Assert.That(profile.nakamaServerKey, Is.EqualTo("injected-nakama"));
            Assert.That(profile.transportKey, Is.EqualTo("injected-transport"));
            CollectionAssert.AreEqual(new[]
            {
                "CUVARA_GATEWAY_HOST", "CUVARA_NAKAMA_HOST", "CUVARA_STATUS_URL", "CUVARA_BUILD_NAKAMA_KEY", "CUVARA_BUILD_TRANSPORT_KEY",
                "CUVARA_BUILD_TLS_PIN_PEM_B64",
            }, requested);
        }

        [Test]
        public void Compose_StatusUrlEnvironment_OverridesEveryJsonOverlayAndTrims()
        {
            const string baseJson = "{\"metadata\":{\"backend.statusUrl\":\"https://base.example.test/status\"}}";
            const string overlayJson = "{\"metadata\":{\"backend.statusUrl\":\"https://overlay.example.test/status\"}}";
            const string localJson = "{\"metadata\":{\"backend.statusUrl\":\"https://local.example.test/status\"}}";

            var profile = BackendProfileBaker.Compose(baseJson, overlayJson, localJson,
                name => name == BackendProfileBaker.StatusUrlEnv ? "  https://status.example.test/status  " : null);

            Assert.That(profile.statusUrl, Is.EqualTo("https://status.example.test/status"));
        }

        [Test]
        public void Compose_StatusUrlEnvironment_AppliesWhenJsonHasNoStatusUrl()
        {
            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}",
                "{\"metadata\":{\"backend.profileName\":\"cloud-test\"}}",
                name => name == BackendProfileBaker.StatusUrlEnv ? "https://status.example.test/status" : null);

            Assert.That(profile.statusUrl, Is.EqualTo("https://status.example.test/status"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t\r\n")]
        public void Compose_StatusUrlEnvironment_AbsentValueLeavesJsonUnchanged(string value)
        {
            // JSON status URLs retain their existing behavior, including HTTP/loopback values.
            const string overlayJson = "{\"metadata\":{\"backend.statusUrl\":\"http://127.0.0.1:9101/status\"}}";
            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", overlayJson,
                name => name == BackendProfileBaker.StatusUrlEnv ? value : null);

            Assert.That(profile.statusUrl, Is.EqualTo("http://127.0.0.1:9101/status"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t\r\n")]
        public void Compose_StatusUrlEnvironment_AbsentValueLeavesMissingStatusUrlUnset(string value)
        {
            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}",
                "{\"metadata\":{\"backend.profileName\":\"cloud-test\"}}",
                name => name == BackendProfileBaker.StatusUrlEnv ? value : null);

            Assert.That(profile.statusUrl, Is.Null);
        }

        [TestCase("http://status.example.test/status", "not https", "status.example.test")]
        [TestCase("/status", "not an absolute", null)]
        [TestCase("https:///status", "empty host", null)]
        [TestCase("https://CLOUD_TEST_CONTENT_HOST/status", "placeholder", "CLOUD_TEST_CONTENT_HOST")]
        [TestCase("https://x.invalid/status", "placeholder", "x.invalid")]
        [TestCase("https://x.invalid./status", "placeholder", "x.invalid.")]
        [TestCase("not a url", "not an absolute", null)]
        public void Compose_StatusUrlEnvironment_RejectsInvalidValueWithoutEchoingInput(string value, string reason, string host)
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", "{\"metadata\":{\"backend.profileName\":\"cloud-test\"}}",
                name => name == BackendProfileBaker.StatusUrlEnv ? value : null));

            StringAssert.Contains("CUVARA_STATUS_URL", error.Message);
            StringAssert.Contains(reason, error.Message);
            StringAssert.DoesNotContain(value, error.Message);
            if (host != null) StringAssert.DoesNotContain(host, error.Message);
        }

        // Throwaway self-signed public test fixture (CN=backend-profile-test), not a backend
        // certificate. Generated once offline; the private key was discarded.
        internal const string TestCertificatePem =
            "-----BEGIN CERTIFICATE-----\n" +
            "MIIDITCCAgmgAwIBAgIUIacmSWFR6E6QF5xeInY/uJP/MIgwDQYJKoZIhvcNAQEL\n" +
            "BQAwHzEdMBsGA1UEAwwUYmFja2VuZC1wcm9maWxlLXRlc3QwIBcNMjYxMjI2MTMw\n" +
            "MDQ4WhgPMjEyNjEyMDIxMzAwNDhaMB8xHTAbBgNVBAMMFGJhY2tlbmQtcHJvZmls\n" +
            "ZS10ZXN0MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAydoMRbA1QQZJ\n" +
            "ozp/2ar5dpB6J5o75AlqQZtpIyHX+9LyaFqhiu+8xmU9l4Tdh8WVQ+cOL+TirEJg\n" +
            "UclXZHi4R4vY4TCdrmICUIXJ7+q1p4kBa2qi18123TciwsMJpHgtmMMI5FGqHyiC\n" +
            "7oh9b/JDCFM5q576mdo3RzO5+2hAs3n7heoNmPNY3+KwqicOHb4VGqVGAF0clYxX\n" +
            "QxlyB7CU+uFF4fdJfTC4Mk2DYyrbh/o23DeY51toLwlNYcNXfHQ1yY04Ag4iBuh2\n" +
            "Y06SgW9f2TzGGW+052hGKxon4t0ly1Q/rIhz+wG88JLhDGOtoXue75QMkuTllkP8\n" +
            "qFLXw6opvwIDAQABo1MwUTAdBgNVHQ4EFgQUM13/TZ5KhTYZWWfl3zWxF6G6cpow\n" +
            "HwYDVR0jBBgwFoAUM13/TZ5KhTYZWWfl3zWxF6G6cpowDwYDVR0TAQH/BAUwAwEB\n" +
            "/zANBgkqhkiG9w0BAQsFAAOCAQEAboT6XUaXkRFvG2dVukNSLGrkdoRRRJK9SUm0\n" +
            "RbT0AiNfnUq/984lbTlvIQxBAWADlvi/hrxKJNlJ1k9SR5Sf2Txa2kpW/N3yyDaT\n" +
            "mM9bJ90CI8uPttIqh4avFfI0I4Dp9G8gfJtFKbuEIpHmCDGFeAt30bFCE4vDkBC/\n" +
            "8FpisxF8ZMMW1it5cWZ5sUFp56CfEeokxEIDq06aaNDoA++XQ8+HvDh6R3vae0cp\n" +
            "cue3Ug2rvAVaVOdgkXbcB3ozBatxsgOMnogIG9hjP97eUXCYhB2urw156OazL9vC\n" +
            "ZPswM1mew8CqWRtf9LVrTW2Xr9VQKGxrGsxqDLLQAfp7I4UUtg==\n" +
            "-----END CERTIFICATE-----\n";

        private static string EncodePinPem(string pem) => Convert.ToBase64String(Encoding.UTF8.GetBytes(pem));

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t\r\n")]
        public void DecodePinPem_AbsentValue_ReturnsNull(string value)
        {
            Assert.That(BackendProfileBaker.DecodePinPem(value), Is.Null);
        }

        [Test]
        public void DecodePinPem_ValidCertificate_PreservesPemText()
        {
            string pem = TestCertificatePem;

            string decoded = BackendProfileBaker.DecodePinPem(EncodePinPem(pem));

            StringAssert.Contains("-----BEGIN CERTIFICATE-----", decoded);
            Assert.That(decoded, Is.EqualTo(pem));
        }

        [Test]
        public void DecodePinPem_Crlf_IsNormalizedToLf()
        {
            string pem = TestCertificatePem;

            string decoded = BackendProfileBaker.DecodePinPem(EncodePinPem(pem.Replace("\n", "\r\n")));

            Assert.That(decoded, Is.EqualTo(pem));
            Assert.That(decoded, Does.Not.Contain("\r"));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("\r")]
        public void DecodePinPem_SurroundingTextAndSecondCertificate_ReturnsOnlyFirstBlock(string newline)
        {
            string pem = ("test-only-prefix\n" + TestCertificatePem + "test-only-suffix\n" + TestCertificatePem)
                .Replace("\n", newline);

            string decoded = BackendProfileBaker.DecodePinPem(EncodePinPem(pem));

            Assert.That(decoded, Is.EqualTo(TestCertificatePem));
        }

        [Test]
        public void DecodePinPem_MissingTrailingNewline_AppendsOne()
        {
            string decoded = BackendProfileBaker.DecodePinPem(EncodePinPem(TestCertificatePem.TrimEnd('\n')));

            Assert.That(decoded, Is.EqualTo(TestCertificatePem));
        }

        [TestCase("PRIVATE KEY", false)]
        [TestCase("PRIVATE KEY", true)]
        [TestCase("RSA PRIVATE KEY", false)]
        [TestCase("EC PRIVATE KEY", false)]
        [TestCase("ENCRYPTED PRIVATE KEY", false)]
        public void DecodePinPem_PrivateKeyMarker_ThrowsWithoutEchoingInput(string label, bool beforeCertificate)
        {
            // Marker-only text, deliberately not an actual private key.
            const string keyBody = "test-only-private-key-marker-not-a-key";
            string keyText = "-----BEGIN " + label + "-----\n" + keyBody + "\n-----END " + label + "-----\n";
            string pem = beforeCertificate ? keyText + TestCertificatePem : TestCertificatePem + keyText;
            string input = EncodePinPem(pem);

            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.DecodePinPem(input));

            StringAssert.Contains("CUVARA_BUILD_TLS_PIN_PEM_B64", error.Message);
            StringAssert.Contains("a private key must never be baked", error.Message);
            StringAssert.DoesNotContain(input, error.Message);
            StringAssert.DoesNotContain(pem, error.Message);
            StringAssert.DoesNotContain(keyText, error.Message);
            StringAssert.DoesNotContain(keyBody, error.Message);
            StringAssert.DoesNotContain(TestCertificatePem, error.Message);
        }

        [Test]
        public void DecodePinPem_InvalidBase64_NamesVariableWithoutEchoingInput()
        {
            const string input = "test-only-invalid-base64!";

            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.DecodePinPem(input));

            StringAssert.Contains("CUVARA_BUILD_TLS_PIN_PEM_B64", error.Message);
            StringAssert.DoesNotContain(input, error.Message);
        }

        [TestCase("test-only-non-pem-text")]
        [TestCase("-----BEGIN CERTIFICATE-----\ntest-only-garbage!\n-----END CERTIFICATE-----\n")]
        [TestCase("-----BEGIN CERTIFICATE-----\ndGVzdC1vbmx5LW5vdC1hLWNlcnRpZmljYXRl\n-----END CERTIFICATE-----\n")]
        public void DecodePinPem_InvalidCertificate_NamesVariableWithoutEchoingInput(string pem)
        {
            string input = EncodePinPem(pem);

            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.DecodePinPem(input));

            StringAssert.Contains("CUVARA_BUILD_TLS_PIN_PEM_B64", error.Message);
            StringAssert.DoesNotContain(input, error.Message);
            StringAssert.DoesNotContain(pem, error.Message);
        }

        private const string CertificateFilesOverlay =
            "{\"metadata\":{\"backend.gatewayTlsCertFile\":\"gateway.pem\",\"backend.nakamaTlsCertFile\":\"nakama.pem\"}}";

        [Test]
        public void Compose_EnvironmentPin_ReplacesBothCertificateFiles()
        {
            string pem = TestCertificatePem;
            string encoded = EncodePinPem(pem);

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", CertificateFilesOverlay,
                name => name == "CUVARA_BUILD_TLS_PIN_PEM_B64" ? encoded : null);

            Assert.That(profile.gatewayTlsPinPem, Is.EqualTo(pem));
            Assert.That(profile.nakamaTlsPinPem, Is.EqualTo(pem));
            Assert.That(profile.gatewayTlsCertFile, Is.Null);
            Assert.That(profile.nakamaTlsCertFile, Is.Null);
        }

        [Test]
        public void Compose_EnvironmentPinWithSurroundingText_BakesOnlyCertificateBlock()
        {
            string encoded = EncodePinPem("test-only-prefix\n" + TestCertificatePem + "test-only-suffix\n");

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", CertificateFilesOverlay,
                name => name == "CUVARA_BUILD_TLS_PIN_PEM_B64" ? encoded : null);

            Assert.That(profile.gatewayTlsPinPem, Is.EqualTo(TestCertificatePem));
            Assert.That(profile.nakamaTlsPinPem, Is.EqualTo(TestCertificatePem));
        }

        [Test]
        public void Compose_AbsentPin_PreservesBothCertificateFiles()
        {
            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", CertificateFilesOverlay, name => null);

            Assert.That(profile.gatewayTlsCertFile, Is.EqualTo("gateway.pem"));
            Assert.That(profile.nakamaTlsCertFile, Is.EqualTo("nakama.pem"));
            Assert.That(profile.gatewayTlsPinPem, Is.Null);
            Assert.That(profile.nakamaTlsPinPem, Is.Null);
        }

        [TestCase(null)]
        [TestCase("")]
        public void Compose_AbsentSecretKeys_AreAllowed(string value)
        {
            BackendProfile profile = null;
            Assert.DoesNotThrow(() => profile = BackendProfileBaker.Compose(
                "{\"metadata\":{}}", CertificateFilesOverlay,
                name => name == "CUVARA_BUILD_NAKAMA_KEY" || name == "CUVARA_BUILD_TRANSPORT_KEY" ? value : null));

            Assert.That(profile.nakamaServerKey, Is.Null.Or.Empty);
            Assert.That(profile.transportKey, Is.Null.Or.Empty);
        }

        [Test]
        public void ProfileJsonRoundTrip_PreservesMultilinePinsByteForByte()
        {
            string pem = TestCertificatePem;
            var original = new BackendProfile { gatewayTlsPinPem = pem, nakamaTlsPinPem = pem };

            Assert.That(BackendProfile.TryParse(JsonUtility.ToJson(original), out var parsed, out var error), Is.True, error);

            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(pem), Encoding.UTF8.GetBytes(parsed.gatewayTlsPinPem));
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(pem), Encoding.UTF8.GetBytes(parsed.nakamaTlsPinPem));
        }

        [TestCase("backend.gatewayHost", "gateway.example.invalid")]
        [TestCase("backend.nakamaHost", "nakama.example.invalid.")]
        public void Compose_RejectsInvalidPlaceholderHosts(string key, string value)
        {
            string overlayJson = "{\"metadata\":{\"" + key + "\":\"" + value + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains(".invalid placeholder", error.Message);
        }

        [TestCase("backend.gatewayHost", "CLOUD_TEST_HOST")]
        [TestCase("backend.nakamaHost", "CLOUD_TEST_HOST")]
        [TestCase("backend.nakamaHost", "FOO_HOST")]
        public void Compose_RejectsUnconfiguredPlaceholderHosts_NamingTheKeyAndTheFix(string key, string value)
        {
            string overlayJson = "{\"metadata\":{\"" + key + "\":\"" + value + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains(key, error.Message);
            StringAssert.Contains("unconfigured placeholder", error.Message);
            StringAssert.Contains(".local.json", error.Message);
            StringAssert.Contains("CUVARA_GATEWAY_HOST", error.Message);
            StringAssert.Contains("CUVARA_NAKAMA_HOST", error.Message);
        }

        private const string PlaceholderOverlay =
            "{\"metadata\":{\"backend.gatewayHost\":\"CLOUD_TEST_HOST\",\"backend.nakamaHost\":\"CLOUD_TEST_HOST\"}}";

        [Test]
        public void Compose_LocalOverlay_WinsOverTheEnvironmentOverlay_AndFixesAPlaceholder()
        {
            const string localJson = "{\"metadata\":{\"backend.gatewayHost\":\"gw.local.example\",\"backend.nakamaHost\":\"nk.local.example\",\"backend.gatewayPort\":\"9000\"}}";

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", PlaceholderOverlay, localJson, name => null);

            Assert.That(profile.gatewayHost, Is.EqualTo("gw.local.example"));
            Assert.That(profile.nakamaHost, Is.EqualTo("nk.local.example"));
            Assert.That(profile.gatewayPort, Is.EqualTo(9000));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Compose_AbsentLocalOverlay_ChangesNothing(string localJson)
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", PlaceholderOverlay, localJson, name => null));
            StringAssert.Contains("backend.gatewayHost", error.Message);
        }

        [Test]
        public void Compose_HostEnvironmentVariables_WinOverTheLocalOverlay()
        {
            const string localJson = "{\"metadata\":{\"backend.gatewayHost\":\"gw.local.example\",\"backend.nakamaHost\":\"nk.local.example\"}}";

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", PlaceholderOverlay, localJson, name =>
                name == "CUVARA_GATEWAY_HOST" ? "gw.env.example" :
                name == "CUVARA_NAKAMA_HOST" ? "nk.env.example" : null);

            Assert.That(profile.gatewayHost, Is.EqualTo("gw.env.example"));
            Assert.That(profile.nakamaHost, Is.EqualTo("nk.env.example"));
        }

        [Test]
        public void Compose_HostEnvironmentVariables_SupplyTheHostWhenTheJsonHoldsOnlyAPlaceholder()
        {
            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", PlaceholderOverlay, name =>
                name == "CUVARA_GATEWAY_HOST" ? "gw.env.example" :
                name == "CUVARA_NAKAMA_HOST" ? "nk.env.example" : null);

            Assert.That(profile.gatewayHost, Is.EqualTo("gw.env.example"));
            Assert.That(profile.nakamaHost, Is.EqualTo("nk.env.example"));
        }

        [Test]
        public void Compose_EmptyHostEnvironmentVariables_AreIgnored()
        {
            const string localJson = "{\"metadata\":{\"backend.gatewayHost\":\"gw.local.example\",\"backend.nakamaHost\":\"nk.local.example\"}}";

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", PlaceholderOverlay, localJson, name =>
                name == "CUVARA_GATEWAY_HOST" ? "" : name == "CUVARA_NAKAMA_HOST" ? "  " : null);

            Assert.That(profile.gatewayHost, Is.EqualTo("gw.local.example"));
            Assert.That(profile.nakamaHost, Is.EqualTo("nk.local.example"));
        }

        [Test]
        public void Compose_HostEnvironmentVariable_ThatIsItselfAPlaceholder_Throws()
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", PlaceholderOverlay, name =>
                    name == "CUVARA_GATEWAY_HOST" ? "SOME_TOKEN" :
                    name == "CUVARA_NAKAMA_HOST" ? "nk.env.example" : null));
            StringAssert.Contains("backend.gatewayHost", error.Message);
        }

        [TestCase("backend.nakamaServerKey")]
        [TestCase("backend.transportKey")]
        public void Compose_LocalOverlay_StillRejectsSecretKeys(string key)
        {
            string localJson = "{\"metadata\":{\"" + key + "\":\"json-secret\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", PlaceholderOverlay, localJson, name => null));
            StringAssert.Contains(key, error.Message);
            StringAssert.Contains("forbidden in JSON", error.Message);
        }

        [Test]
        public void Compose_LocalOverlay_StillRejectsUnknownBackendKeys()
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", PlaceholderOverlay, "{\"metadata\":{\"backend.gateWayHost\":\"gw.example.com\"}}", name => null));
            StringAssert.Contains("Unknown backend metadata key", error.Message);
        }

        [Test]
        public void ExpectedSglId_LocalOverlayWinsOverTheEnvironmentOverlay()
        {
            string local = "{\"metadata\":{\"backend.expectedSglId\":\"" + SomeSglId + "\"}}";
            string overlay = "{\"metadata\":{\"backend.expectedSglId\":\"sgl1-sha256:" + new string('d', 64) + "\"}}";

            Assert.That(BackendProfileBaker.ExpectedSglId("{\"metadata\":{}}", overlay, local), Is.EqualTo(SomeSglId));
            Assert.That(BackendProfileBaker.ExpectedSglId("{\"metadata\":{}}", overlay, null), Does.StartWith("sgl1-sha256:d"));
        }

        [Test]
        public void Compose_RejectsUnknownBackendMetadata()
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}",
                "{\"metadata\":{\"backend.gateWayHost\":\"gateway.example.com\"}}",
                name => null));
            StringAssert.Contains("Unknown backend metadata key", error.Message);
        }

        [Test]
        public void Compose_RequiresBackendMetadataInOverlay()
        {
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\"}}",
                "{\"metadata\":{\"description\":\"test\"}}",
                name => null));
            StringAssert.Contains("overlay must contain backend.*", error.Message);
        }

        [TestCase("backend.gatewayPort", "0", "1..65535")]
        [TestCase("backend.nakamaPort", "65536", "1..65535")]
        [TestCase("backend.gatewayPort", "70000", "1..65535")]
        public void Compose_ValidatesPorts(string key, string value, string message)
        {
            string overlayJson = "{\"metadata\":{\"" + key + "\":\"" + value + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains(key, error.Message);
            StringAssert.Contains(message, error.Message);
        }

        [TestCase("backend.gatewayTls", "perhaps")]
        [TestCase("backend.sealed", "2")]
        public void Compose_ValidatesBooleans(string key, string value)
        {
            string overlayJson = "{\"metadata\":{\"" + key + "\":\"" + value + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains(key, error.Message);
            StringAssert.Contains("must be", error.Message);
        }

        [TestCase("ftp")]
        [TestCase("HTTPS")]
        public void Compose_ValidatesNakamaScheme(string scheme)
        {
            string overlayJson = "{\"metadata\":{\"backend.nakamaScheme\":\"" + scheme + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains("backend.nakamaScheme must be http or https", error.Message);
        }

        private static readonly string SomeSglId = "sgl1-sha256:" + new string('c', 64);

        [Test]
        public void Compose_AcceptsExpectedSglId_WithoutBakingItIntoTheProfile()
        {
            string overlayJson = "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\",\"backend.expectedSglId\":\"" + SomeSglId + "\"}}";

            var profile = BackendProfileBaker.Compose("{\"metadata\":{}}", overlayJson, name => null);

            Assert.That(profile.gatewayHost, Is.EqualTo("gateway.example.com"));
            Assert.That(JsonUtility.ToJson(profile), Does.Not.Contain("sgl").IgnoreCase,
                "the expected id is a build input; the runtime profile must not carry it");
            Assert.That(BackendProfileBaker.ExpectedSglId("{\"metadata\":{}}", overlayJson), Is.EqualTo(SomeSglId));
        }

        [Test]
        public void Compose_ExpectedSglIdInBase_IsAccepted_AndEmptyMeansAbsent()
        {
            string baseJson = "{\"metadata\":{\"backend.expectedSglId\":\"" + SomeSglId + "\"}}";
            const string overlayJson = "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\",\"backend.expectedSglId\":\"\"}}";

            Assert.DoesNotThrow(() => BackendProfileBaker.Compose(baseJson, overlayJson, name => null));
            Assert.That(BackendProfileBaker.ExpectedSglId(baseJson, overlayJson), Is.Null);
        }

        [TestCase("sgl1-sha256:abc")]
        [TestCase("SGL1-SHA256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        [TestCase("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        public void Compose_RejectsMalformedExpectedSglId(string value)
        {
            string overlayJson = "{\"metadata\":{\"backend.gatewayHost\":\"gateway.example.com\",\"backend.expectedSglId\":\"" + value + "\"}}";
            var error = Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(
                "{\"metadata\":{}}", overlayJson, name => null));
            StringAssert.Contains("backend.expectedSglId", error.Message);
        }

        [Test]
        public void ShippedProfiles_StillCompose_AndTheExpectedSglIdKeyIsReadable()
        {
            string configRoot = Path.Combine(Application.dataPath, "../BuildConfig");
            string baseJson = File.ReadAllText(Path.Combine(configRoot, "base.json"));
            foreach (string environment in new[] { "cloud-test", "development", "staging", "production" })
            {
                string path = Path.Combine(configRoot, environment + ".json");
                if (!File.Exists(path)) continue;
                string overlayJson = File.ReadAllText(path);
                // Only cloud-test carries backend.* today; the others are not bakeable profiles.
                // Its hosts are a placeholder, so it composes only once a host is supplied.
                if (environment == "cloud-test")
                {
                    Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(baseJson, overlayJson, name => null), environment);
                    Assert.DoesNotThrow(() => BackendProfileBaker.Compose(baseJson, overlayJson, name =>
                        name == "CUVARA_GATEWAY_HOST" || name == "CUVARA_NAKAMA_HOST" ? "host.example.com" : null), environment);
                }
                Assert.DoesNotThrow(() => BackendProfileBaker.ExpectedSglId(baseJson, overlayJson), environment);
            }
        }

        [Test]
        public void Compose_OverlayValuesWinOverBase()
        {
            const string baseJson = "{\"metadata\":{\"backend.gatewayHost\":\"base.example.com\",\"backend.gatewayPort\":\"7000\",\"backend.mapId\":\"base-map\"}}";
            const string overlayJson = "{\"metadata\":{\"backend.gatewayHost\":\"overlay.example.com\",\"backend.gatewayPort\":\"7777\",\"backend.mapId\":\"overlay-map\"}}";

            var profile = BackendProfileBaker.Compose(baseJson, overlayJson, name => null);

            Assert.That(profile.gatewayHost, Is.EqualTo("overlay.example.com"));
            Assert.That(profile.gatewayPort, Is.EqualTo(7777));
            Assert.That(profile.mapId, Is.EqualTo("overlay-map"));
        }

        [Test]
        public void CloudTestOverlay_ShipsAPlaceholderHost_WithTlsAndSealing()
        {
            string configRoot = Path.Combine(Application.dataPath, "../BuildConfig");
            string baseJson = File.ReadAllText(Path.Combine(configRoot, "base.json"));
            string overlayJson = File.ReadAllText(Path.Combine(configRoot, "cloud-test.json"));

            // The tracked file must never carry an address: it composes only once one is supplied.
            Assert.Throws<InvalidOperationException>(() => BackendProfileBaker.Compose(baseJson, overlayJson, name => null));
            StringAssert.Contains("\"backend.gatewayHost\": \"CLOUD_TEST_HOST\"", overlayJson);
            StringAssert.Contains("\"backend.nakamaHost\": \"CLOUD_TEST_HOST\"", overlayJson);
            Assert.That(Regex.IsMatch(overlayJson, @"\b\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\b"), Is.False,
                "BuildConfig/cloud-test.json must not hold an IP address");

            var profile = BackendProfileBaker.Compose(baseJson, overlayJson, name =>
                name == "CUVARA_GATEWAY_HOST" || name == "CUVARA_NAKAMA_HOST" ? "host.example.com" : null);

            Assert.That(profile.gatewayHost, Is.EqualTo("host.example.com"));
            Assert.That(profile.nakamaHost, Is.EqualTo("host.example.com"));
            Assert.That(profile.nakamaScheme, Is.EqualTo("https"));
            Assert.That(profile.nakamaPort, Is.EqualTo(7350));
            Assert.That(profile.gatewayPort, Is.EqualTo(8000));
            Assert.That(profile.gatewayTls, Is.True);
            Assert.That(profile.@sealed, Is.True);
            Assert.That(profile.gatewayTlsCertFile, Is.EqualTo("gateway.pem"));
            Assert.That(profile.nakamaTlsCertFile, Is.EqualTo("nakama.pem"));
            Assert.That(profile.nakamaServerKey, Is.Null.Or.Empty, "server key must come from the environment, never the overlay");
            Assert.That(profile.transportKey, Is.Null.Or.Empty, "transport key must come from the environment, never the overlay");
        }

        [Test]
        public void CloudTestOverlay_ExpectedSglId_IsTheIdTheClientCompilesIn()
        {
            string configRoot = Path.Combine(Application.dataPath, "../BuildConfig");
            string baseJson = File.ReadAllText(Path.Combine(configRoot, "base.json"));
            string overlayJson = File.ReadAllText(Path.Combine(configRoot, "cloud-test.json"));

            Assert.That(BackendProfileBaker.ExpectedSglId(baseJson, overlayJson),
                Is.EqualTo(global::Shared.GameLogic.SglIdentity.Id),
                "BuildConfig/cloud-test.json must name the id of the sgl-v* tag pinned in Packages/manifest.json");
        }

        [Test]
        public void Parses_AllProfileFields_AndMapsToRuntimeNames()
        {
            const string json = "{\"profileName\":\"cloud\",\"gatewayHost\":\"gw\",\"gatewayPort\":443," +
                "\"nakamaScheme\":\"https\",\"nakamaHost\":\"nk\",\"nakamaPort\":7443," +
                "\"nakamaServerKey\":\"build-key\",\"mapId\":\"map_cloud\",\"statusUrl\":\"https://status\"," +
                "\"gatewayTls\":true,\"gatewayTlsCertFile\":\"gw.pem\",\"nakamaTlsCertFile\":\"nk.pem\"," +
                "\"sealed\":true,\"transportKey\":\"runtime-key\"}";
            Assert.That(BackendProfile.TryParse(json, out var profile, out var error), Is.True, error);
            Assert.That(profile.profileName, Is.EqualTo("cloud"));
            var names = new[] { "GATEWAY_HOST", "GATEWAY_PORT", "NAKAMA_SCHEME", "NAKAMA_HOST", "NAKAMA_PORT",
                "NAKAMA_SERVER_KEY", "MAP_ID", "STATUS_URL", "GATEWAY_TLS", "GATEWAY_TLS_CERT", "NAKAMA_TLS_CERT", "SEALED", "TRANSPORT_KEY" };
            var expected = new[] { "gw", "443", "https", "nk", "7443", "build-key", "map_cloud", "https://status",
                "1", Path.Combine("certs", "gw.pem"), Path.Combine("certs", "nk.pem"), "1", "runtime-key" };
            for (int i = 0; i < names.Length; i++)
                Assert.That(profile.Lookup("CUVARA_" + names[i], "certs"), Is.EqualTo(expected[i]), names[i]);
        }

        [Test]
        public void UnsetFields_AndUnknownNames_ReturnNull()
        {
            var profile = new BackendProfile();
            foreach (string name in new[] { "GATEWAY_HOST", "GATEWAY_PORT", "NAKAMA_SCHEME", "NAKAMA_HOST", "NAKAMA_PORT",
                "NAKAMA_SERVER_KEY", "MAP_ID", "STATUS_URL", "GATEWAY_TLS", "GATEWAY_TLS_CERT", "NAKAMA_TLS_CERT", "SEALED", "TRANSPORT_KEY", "UNKNOWN" })
                Assert.That(profile.Lookup("CUVARA_" + name, null), Is.Null, name);
        }

        [Test]
        public void CertificatePaths_RelativeUsesDirectory_AbsoluteIsPreserved()
        {
            string absolute = Path.Combine(Path.GetTempPath(), "nakama.pem");
            var profile = new BackendProfile { gatewayTlsCertFile = "gateway.pem", nakamaTlsCertFile = absolute };
            Assert.That(profile.Lookup("CUVARA_GATEWAY_TLS_CERT", "certs"), Is.EqualTo(Path.Combine("certs", "gateway.pem")));
            Assert.That(profile.Lookup("CUVARA_NAKAMA_TLS_CERT", "certs"), Is.EqualTo(absolute));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  \r\n")]
        public void EmptyProfile_IsRejectedWithEmptyError(string json)
        {
            Assert.That(BackendProfile.TryParse(json, out var profile, out var error), Is.False);
            Assert.That(profile, Is.Null);
            Assert.That(error, Is.EqualTo("empty"));
            Assert.That(BackendCommandLine.LoadProfile(json, "test"), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("not-json")]
        [TestCase("{\"gatewayHost\":")]
        [TestCase("{} trailing")]
        public void MalformedProfile_IsIgnoredWithAnError(string json)
        {
            LogAssert.Expect(LogType.Error, new Regex(@"\[Backend\] baked profile from test ignored: .+"));
            Assert.That(BackendCommandLine.LoadProfile(json, "test"), Is.Null);
        }

        [TestCase("gatewayPort", -1)]
        [TestCase("gatewayPort", 65536)]
        [TestCase("nakamaPort", -1)]
        [TestCase("nakamaPort", 65536)]
        public void InvalidPorts_NameTheField(string field, int port)
        {
            Assert.That(BackendProfile.TryParse("{\"" + field + "\":" + port + "}", out var profile, out var error), Is.False);
            Assert.That(profile, Is.Null);
            StringAssert.Contains(field, error);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(65535)]
        public void PortBoundaries_AreValid(int port)
        {
            Assert.That(BackendProfile.TryParse("{\"gatewayPort\":" + port + ",\"nakamaPort\":" + port + "}", out _, out var error), Is.True, error);
        }

        [TestCase("")]
        [TestCase("http")]
        [TestCase("https")]
        public void SupportedScheme_IsValid(string scheme)
        {
            Assert.That(BackendProfile.TryParse("{\"nakamaScheme\":\"" + scheme + "\"}", out _, out var error), Is.True, error);
        }

        [TestCase("ftp")]
        [TestCase("HTTPS")]
        public void UnsupportedScheme_NamesTheField(string scheme)
        {
            Assert.That(BackendProfile.TryParse("{\"nakamaScheme\":\"" + scheme + "\"}", out _, out var error), Is.False);
            StringAssert.Contains("nakamaScheme", error);
        }

        [Test]
        public void ValidProfile_LogsOnlySetFieldNamesAndProfileName()
        {
            const string json = "{\"profileName\":\"cloud-test\",\"nakamaServerKey\":\"private-nakama-value\",\"transportKey\":\"private-transport-value\"}";
            LogAssert.Expect(LogType.Log, "[Backend] baked profile 'cloud-test' from test; fields set: nakamaServerKey, transportKey");
            var profile = BackendCommandLine.LoadProfile(json, "test");
            Assert.That(profile.nakamaServerKey, Is.EqualTo("private-nakama-value"));
            Assert.That(profile.transportKey, Is.EqualTo("private-transport-value"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void FlatObject_HandlesWhitespaceEscapesAndNestedSiblings()
        {
            const string json = " { \"before\": [1, {\"metadata\": {\"wrong\":\"value\"}}, false, null], " +
                "\"metadata\": {\"escaped\\\"key\":\"quote\\\" slash\\\\ newline\\n unicode\\u0041\",\"empty\":\"\",\"nonString\":42}, " +
                "\"after\": {\"nested\":[true, -2.3e+2]} } ";
            var values = BackendProfile.ReadFlatObject(json, "metadata");
            Assert.That(values.Count, Is.EqualTo(2));
            Assert.That(values["escaped\"key"], Is.EqualTo("quote\" slash\\ newline\n unicodeA"));
            Assert.That(values["empty"], Is.Empty);
        }

        [Test]
        public void FlatObject_AbsentIsNull_EmptyIsEmpty()
        {
            Assert.That(BackendProfile.ReadFlatObject("{\"nested\":{\"metadata\":{}}}", "metadata"), Is.Null);
            Assert.That(BackendProfile.ReadFlatObject("{\"metadata\":{}}", "metadata"), Is.Empty);
        }

        [TestCase("{\"metadata\":{\"key\":\"unterminated}}")]
        [TestCase("{\"metadata\":{},}")]
        [TestCase("{\"metadata\":{}} trailing")]
        [TestCase("{\"metadata\":[]}")]
        [TestCase("{\"other\":[1,]}")]
        [TestCase("{\"other\":01}")]
        [TestCase("{\"other\":1.}")]
        [TestCase("{\"other\":truefalse}")]
        [TestCase("{\"other\":\"\\q\"}")]
        [TestCase("[]")]
        [TestCase(null)]
        public void FlatObject_MalformedInput_Throws(string json)
        {
            Assert.Throws<FormatException>(() => BackendProfile.ReadFlatObject(json, "metadata"));
        }

        [Test]
        public void NoAcceptAnyTlsOption_InSettingsOrProfile_OrUnknownJson()
        {
            foreach (Type type in new[] { typeof(BackendCommandLine.Settings), typeof(BackendProfile) })
                foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                    if (member is FieldInfo || member is PropertyInfo)
                        Assert.That(Regex.IsMatch(member.Name, "Insecure|AcceptAny|SkipVerify|Bypass", RegexOptions.IgnoreCase), Is.False, member.Name);

            Assert.That(BackendProfile.TryParse("{\"acceptAnyCertificate\":true}", out var profile, out var error), Is.True, error);
            var settings = BackendCommandLine.Resolve(null, BackendCommandLine.Layer(null, null, profile, "certs"), "localhost", 8000, "map_01", null);
            Assert.That(settings.GatewayTlsCertPath, Is.Null);
            Assert.That(settings.NakamaTlsCertPath, Is.Null);
            Assert.That(settings.GatewayTls, Is.False);
        }
    }
}
