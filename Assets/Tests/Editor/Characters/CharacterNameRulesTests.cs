namespace Tests.Editor.Characters
{
    using NUnit.Framework;
    using Scripts.Session;
    using Scripts.UI.Characters;

    /// <summary>
    /// <see cref="CharacterNameRules"/>: the picker's pre-check catches only an empty or
    /// over-long name and leaves every other rule to the server.
    /// </summary>
    public sealed class CharacterNameRulesTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void EmptyOrBlank_IsMissing(string name)
        {
            Assert.That(CharacterNameRules.Validate(name), Is.EqualTo(CharacterNameRules.MissingName));
        }

        [Test]
        public void OverTheCap_IsTooLong_AfterTrimming()
        {
            Assert.That(CharacterNameRules.Validate(new string('a', CharacterNameRules.MaxLength + 1)), Is.EqualTo(CharacterNameRules.TooLong));
            Assert.That(CharacterNameRules.Validate("  " + new string('a', CharacterNameRules.MaxLength) + "  "), Is.Null, "surrounding blanks do not count");
        }

        [TestCase("Ab")]
        [TestCase("name with space")]
        [TestCase("Ünïcode")]
        public void OtherServerRules_AreLeftToTheServer(string name)
        {
            Assert.That(CharacterNameRules.Validate(name), Is.Null);
        }

        [Test]
        public void Normalize_Trims_AndNeverReturnsNull()
        {
            Assert.That(CharacterNameRules.Normalize("  Alpha "), Is.EqualTo("Alpha"));
            Assert.That(CharacterNameRules.Normalize(null), Is.Empty);
        }

        [Test]
        public void TheCap_MatchesTheSessionMirrorOfTheServerRule()
        {
            Assert.That(CharacterNameRules.MaxLength, Is.EqualTo(CharacterSelection.NameMaxLength));
        }
    }
}
