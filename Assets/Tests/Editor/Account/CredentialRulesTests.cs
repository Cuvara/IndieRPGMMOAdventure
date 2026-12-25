namespace Tests.Editor.Account
{
    using NUnit.Framework;
    using Scripts.UI.Account;

    /// <summary>
    /// <see cref="CredentialRules"/> at every boundary: email shape, email length 10..255 and
    /// password length 8..128.
    /// </summary>
    public sealed class CredentialRulesTests
    {
        private const string GoodEmail = "player@example.com";
        private const string GoodPassword = "password";

        [Test]
        public void Valid_ReturnsNull()
        {
            Assert.That(CredentialRules.Validate(GoodEmail, GoodPassword), Is.Null);
        }

        [Test]
        public void Email_IsTrimmedBeforeEveryCheck()
        {
            Assert.That(CredentialRules.NormalizeEmail("  " + GoodEmail + " \t"), Is.EqualTo(GoodEmail));
            Assert.That(CredentialRules.NormalizeEmail(null), Is.Empty);
            Assert.That(CredentialRules.Validate("  " + GoodEmail + " ", GoodPassword), Is.Null);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("playerexample.com")]
        [TestCase("@example.com")]
        [TestCase("player@@example.com")]
        [TestCase("player@exa@mple.com")]
        [TestCase("player@examplecom")]
        [TestCase("player@.examplecom")]
        [TestCase("player@examplecom.")]
        [TestCase("play er@example.com")]
        [TestCase("player@exam\tple.com")]
        public void Email_WithoutTheShape_IsInvalid(string email)
        {
            Assert.That(CredentialRules.Validate(email, GoodPassword), Is.EqualTo(CredentialRules.InvalidEmail));
        }

        [Test]
        public void Email_NineCharacters_IsTooShort_TenIsAccepted()
        {
            const string nine = "ab@cde.fg";
            const string ten = "abc@cde.fg";
            Assert.That(nine.Length, Is.EqualTo(CredentialRules.MinEmailLength - 1));
            Assert.That(ten.Length, Is.EqualTo(CredentialRules.MinEmailLength));

            Assert.That(CredentialRules.Validate(nine, GoodPassword), Is.EqualTo(CredentialRules.EmailLength));
            Assert.That(CredentialRules.Validate(ten, GoodPassword), Is.Null);
        }

        [Test]
        public void Email_255Characters_IsAccepted_256IsTooLong()
        {
            const string domain = "@example.com";
            var max = new string('a', CredentialRules.MaxEmailLength - domain.Length) + domain;
            var over = "a" + max;
            Assert.That(max.Length, Is.EqualTo(255));
            Assert.That(over.Length, Is.EqualTo(256));

            Assert.That(CredentialRules.Validate(max, GoodPassword), Is.Null);
            Assert.That(CredentialRules.Validate(over, GoodPassword), Is.EqualTo(CredentialRules.EmailLength));
        }

        [Test]
        public void Password_SevenCharacters_IsTooShort_EightIsAccepted()
        {
            Assert.That(CredentialRules.MinPasswordLength, Is.EqualTo(8));
            Assert.That(CredentialRules.Validate(GoodEmail, "1234567"), Is.EqualTo(CredentialRules.PasswordTooShort));
            Assert.That(CredentialRules.Validate(GoodEmail, "12345678"), Is.Null);
        }

        [Test]
        public void Password_128Characters_IsAccepted_129IsTooLong()
        {
            Assert.That(CredentialRules.Validate(GoodEmail, new string('p', 128)), Is.Null);
            Assert.That(CredentialRules.Validate(GoodEmail, new string('p', 129)), Is.EqualTo(CredentialRules.PasswordTooLong));
        }

        [Test]
        public void Password_IsNotTrimmed_AndNullIsTooShort()
        {
            Assert.That(CredentialRules.Validate(GoodEmail, "  1234  "), Is.Null, "8 characters as typed");
            Assert.That(CredentialRules.Validate(GoodEmail, null), Is.EqualTo(CredentialRules.PasswordTooShort));
        }

        [Test]
        public void Messages_NeverContainTheCredentials()
        {
            const string secret = "hunter2";
            var message = CredentialRules.Validate(GoodEmail, secret);
            Assert.That(message, Is.Not.Null);
            Assert.That(message, Does.Not.Contain(secret));
            Assert.That(message, Does.Not.Contain(GoodEmail));
        }
    }
}
