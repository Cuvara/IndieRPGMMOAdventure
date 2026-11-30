namespace Tests.Editor.Economy.Core
{
    using System.Linq;
    using NUnit.Framework;
    using Scripts.Gameplay.Economy;
    using Shared.GameLogic.Content;

    public sealed class EconomyCatalogParserTests
    {
        private const string CatalogJson = @"{
            ""schema"":""cuvara.economy-catalog/1"", ""default_locale"":""en"",
            ""currencies"":[
                {""id"":""pearls"",""name"":{""en"":""Pearls"",""vi"":""Ngoc""},""holder"":""account"",""kind"":""premium"",""hud_visible"":true,""cap"":9007199254740993},
                {""id"":""retired"",""name"":{""en"":""Old""},""holder"":""account"",""kind"":""soft"",""hud_visible"":true,""deprecated"":true},
                {""id"":""renown"",""name"":{""en"":""Renown""},""holder"":""character"",""kind"":""progression"",""hud_visible"":true},
                {""id"":""hidden"",""name"":{""en"":""Hidden""},""holder"":""account"",""kind"":""soft""}
            ],
            ""items"":[{
                ""id"":""tea"",""name"":{""en"":""Tea"",""pt-br"":""Cha""},""description"":{""en"":""Warm""},
                ""slot"":""none"",""rarity"":""common"",""stack_max"":20,""attack"":1,""defense"":2,""level_requirement"":3,
                ""icon"":{""url"":""https://example.test/tea.png"",""sha256"":""abc"",""width"":32,""height"":64},
                ""visual_key"":""drops/tea"",""sell_value"":[{""resource_id"":""pearls"",""delta"":2}],
                ""use_effect"":{""type"":""grant_changeset"",""params"":{""entries"":[{""resource_id"":""renown"",""delta"":5}],""tag"":""tea""}}
            }],
            ""vendors"":[{""id"":""host"",""name"":{""en"":""Host""},""offer_ids"":[""tea_offer""]}],
            ""offers"":[{""id"":""tea_offer"",""name"":{""en"":""Tea time""},""cost"":[{""resource_id"":""pearls"",""delta"":3}],""give"":[{""resource_id"":""tea"",""delta"":1}],""level_requirement"":2}],
            ""bundles"":[{""id"":""pearls_small"",""name"":{""en"":""Pearls""},""products"":{""fake"":""test.pearls"",""apple"":""ios.pearls""},""give"":[{""resource_id"":""pearls"",""delta"":100}]}],
            ""future_server_field"":{""anything"":true}
        }";

        [Test]
        public void HudCurrencies_UseCatalogOrderAndFlagsWithoutAssumingAnyCurrencyId()
        {
            Assert.That(EconomyCatalogParser.TryParse(CatalogJson, 17, "h17", out var catalog, out var error), Is.True, error);
            Assert.That(catalog.HudCurrencies.Select(c => c.Id), Is.EqualTo(new[] { "pearls", "renown" }));
            Assert.That(catalog.Currencies.Count, Is.EqualTo(4), "deprecated definitions remain available for existing holdings");
            Assert.That(catalog.Version, Is.EqualTo(17));
            Assert.That(catalog.Hash, Is.EqualTo("h17"));
            Assert.That(catalog.DefaultLocale, Is.EqualTo("en"));
            Assert.That(catalog.Currencies[0].Cap, Is.EqualTo(9007199254740993L), "Int64 values must not round through double");
        }

        [Test]
        public void ItemsVendorsOffersAndBundles_ReuseSharedDefinitionsAndLocalizedMetadata()
        {
            Assert.That(EconomyCatalogParser.TryParse(CatalogJson, 17, "h17", out var catalog, out var error), Is.True, error);
            var tea = catalog.Items["tea"];
            Assert.That(tea, Is.TypeOf<ItemDefinition>());
            Assert.That(CatalogText.Resolve(tea.LocalizedName, "pt-BR", "en"), Is.EqualTo("Cha"));
            Assert.That(tea.Description.Get("en", "en"), Is.EqualTo("Warm"));
            Assert.That(tea.Icon.Url, Is.EqualTo("https://example.test/tea.png"));
            Assert.That(tea.Icon.Sha256, Is.EqualTo("abc"));
            Assert.That(tea.Icon.Width, Is.EqualTo(32));
            Assert.That(tea.Icon.Height, Is.EqualTo(64));
            Assert.That(tea.VisualKey, Is.EqualTo("drops/tea"));
            Assert.That(tea.StackMax, Is.EqualTo(20));
            Assert.That(tea.Attack, Is.EqualTo(1));
            Assert.That(tea.Defense, Is.EqualTo(2));
            Assert.That(tea.LevelRequirement, Is.EqualTo(3));
            Assert.That(tea.SellValue[0].Delta, Is.EqualTo(2));
            Assert.That(tea.UseEffect.Type, Is.EqualTo(ItemUseEffectType.GrantChangeset));
            Assert.That(tea.UseEffect.Entries[0].ResourceId, Is.EqualTo("renown"));
            Assert.That(tea.UseEffect.Params["tag"], Is.EqualTo("tea"));
            Assert.That(catalog.Vendors[0].OfferIds, Is.EqualTo(new[] { "tea_offer" }));
            Assert.That(catalog.Offers[0].Cost[0].Delta, Is.EqualTo(3));
            Assert.That(catalog.Offers[0].Give[0].ResourceId, Is.EqualTo("tea"));
            Assert.That(catalog.Offers[0].LevelRequirement, Is.EqualTo(2));
            Assert.That(catalog.Bundles[0].Products["fake"], Is.EqualTo("test.pearls"));
        }

        [Test]
        public void EmptyCatalog_AndMissingOptionalCollections_AreEmptySnapshots()
        {
            Assert.That(EconomyCatalogParser.TryParse("{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"vi\"}", 0, null, out var catalog, out var error), Is.True, error);
            Assert.That(catalog.HudCurrencies, Is.Empty);
            Assert.That(catalog.Items, Is.Empty);
            Assert.That(catalog.Vendors, Is.Empty);
            Assert.That(catalog.Offers, Is.Empty);
            Assert.That(catalog.Bundles, Is.Empty);
            Assert.That(EconomyCatalogView.Empty.Currencies, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("[]")]
        [TestCase("{\"schema\":\"future\",\"default_locale\":\"en\"}")]
        [TestCase("{\"schema\":\"cuvara.economy-catalog/1\"}")]
        [TestCase("{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\",\"currencies\":{}}")]
        [TestCase("{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\",}")]
        [TestCase("{\"schema\":\"cuvara.economy-catalog/1\",\"default_locale\":\"en\"} trailing")]
        public void MalformedCatalog_IsRejectedWithAnError(string json)
        {
            Assert.That(EconomyCatalogParser.TryParse(json, 0, "", out var catalog, out var error), Is.False);
            Assert.That(catalog, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [TestCase("\"holder\":\"account\"", "\"holder\":\"bank\"")]
        [TestCase("\"kind\":\"premium\"", "\"kind\":\"1\"")]
        [TestCase("\"hud_visible\":true", "\"hud_visible\":\"true\"")]
        [TestCase("\"cap\":9007199254740993", "\"cap\":9223372036854775808")]
        [TestCase("\"cap\":9007199254740993", "\"cap\":1.5")]
        [TestCase("\"id\":\"hidden\"", "\"id\":\"pearls\"")]
        public void InvalidFieldTypesEnumsAndDuplicateIds_AreRejected(string original, string replacement)
        {
            Assert.That(EconomyCatalogParser.TryParse(CatalogJson.Replace(original, replacement), 1, "h", out _, out var error), Is.False);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }
    }
}
