namespace Tests.Editor.Economy.Core
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Shared.GameLogic.Content;

    public sealed class CatalogTextTests
    {
        private static LocalizedText Text() => new LocalizedText(new Dictionary<string, string>
        {
            { "en", "Default" }, { "pt", "Language" }, { "pt-br", "Exact" }, { "vi", "Vietnamese" }, { "fr", " " },
        });

        [TestCase("pt-br", "en", "Exact")]
        [TestCase("PT_BR", "en", "Exact")]
        [TestCase("pt-PT", "en", "Language")]
        [TestCase("de", "vi", "Vietnamese")]
        [TestCase("fr", "en", "Default")]
        [TestCase(null, "en", "Default")]
        public void Resolve_UsesExactThenLanguageThenDefault(string locale, string fallback, string expected)
        {
            Assert.That(CatalogText.Resolve(Text(), locale, fallback), Is.EqualTo(expected));
        }

        [Test]
        public void Resolve_FallsBackToAnyNonBlankValue_ThenEmpty()
        {
            var only = new LocalizedText(new Dictionary<string, string> { { "fr", " " }, { "ja", "Tea" } });
            Assert.That(CatalogText.Resolve(only, "de", "en"), Is.EqualTo("Tea"));
            Assert.That(CatalogText.Resolve(new LocalizedText(new Dictionary<string, string>()), "de", "en"), Is.Empty);
            Assert.That(CatalogText.Resolve(null, "de", "en"), Is.Empty);
            Assert.That(CatalogText.Resolve(new LocalizedText(new Dictionary<string, string> { { "en", " " } }), "de", "en"), Is.Empty);
        }

        [Test]
        public void Resolve_NormalizesLocaleMapKeys()
        {
            var mixed = new LocalizedText(new Dictionary<string, string> { { "PT_br", "Exact" } });
            Assert.That(CatalogText.Resolve(mixed, "pt-BR", "en"), Is.EqualTo("Exact"));
        }
    }
}
