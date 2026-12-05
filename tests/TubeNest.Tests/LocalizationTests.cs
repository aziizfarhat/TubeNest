using System.ComponentModel;
using System.Reflection;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

public class LocalizationTests
{
    private static IReadOnlyList<LanguageCatalog> LoadCatalogs() =>
        LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly);

    private static LanguageCatalog Catalog(string code, params (string Key, string Value)[] entries) =>
        new(
            new LanguageInfo(code, code.ToUpperInvariant(), code),
            entries.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal));

    [Fact]
    public void Embedded_catalogs_contain_every_registered_language()
    {
        var codes = LoadCatalogs().Select(catalog => catalog.Info.Code).ToArray();

        Assert.Equal(
            new[] { "ar", "de", "en", "es", "fr", "it", "ja", "ko", "pt-BR", "ru", "uk", "zh-CN" },
            codes.OrderBy(code => code, StringComparer.Ordinal));
    }

    [Fact]
    public void Every_language_defines_the_same_keys_as_english()
    {
        var catalogs = LoadCatalogs();
        var englishKeys = catalogs.Single(c => c.Info.Code == "en").Strings.Keys.ToHashSet(StringComparer.Ordinal);

        foreach (var catalog in catalogs.Where(c => c.Info.Code != "en"))
        {
            // Japanese, Chinese and Korean only use the CLDR "other" plural form, so the
            // unused variants are not required. Every other key must be present.
            var requiredCategories = LocalizationPlural.RequiredCategoriesFor(catalog.Info.Code);
            var required = englishKeys
                .Where(key => !LocalizationPlural.IsCountedVariant(key, out _, out var category) ||
                              requiredCategories.Contains(category))
                .ToArray();

            var missing = required.Except(catalog.Strings.Keys, StringComparer.Ordinal).ToArray();
            var extra = catalog.Strings.Keys.Except(englishKeys, StringComparer.Ordinal).ToArray();

            Assert.True(missing.Length == 0, $"{catalog.Info.Code} is missing keys: {string.Join(", ", missing)}");
            Assert.True(extra.Length == 0, $"{catalog.Info.Code} has unknown keys: {string.Join(", ", extra)}");
        }
    }

    [Fact]
    public void Language_metadata_is_exposed_for_the_selector()
    {
        var service = new LocalizationService(LoadCatalogs());

        Assert.Equal(
            new[] { "ar", "de", "en", "es", "fr", "it", "ja", "ko", "pt-BR", "ru", "uk", "zh-CN" },
            service.AvailableLanguages.Select(info => info.Code));
        Assert.Equal("Français", service.AvailableLanguages.Single(info => info.Code == "fr").NativeName);
        Assert.Equal("العربية", service.AvailableLanguages.Single(info => info.Code == "ar").NativeName);
        Assert.Equal("Italiano", service.AvailableLanguages.Single(info => info.Code == "it").NativeName);
        Assert.Equal("Deutsch", service.AvailableLanguages.Single(info => info.Code == "de").NativeName);
        Assert.Equal("Español", service.AvailableLanguages.Single(info => info.Code == "es").NativeName);
        Assert.Equal(
            "Português (Brasil)",
            service.AvailableLanguages.Single(info => info.Code == "pt-BR").NativeName);
        Assert.Equal("Русский", service.AvailableLanguages.Single(info => info.Code == "ru").NativeName);
        Assert.Equal("Українська", service.AvailableLanguages.Single(info => info.Code == "uk").NativeName);
        Assert.Equal("日本語", service.AvailableLanguages.Single(info => info.Code == "ja").NativeName);
        Assert.Equal("中文（简体）", service.AvailableLanguages.Single(info => info.Code == "zh-CN").NativeName);
        Assert.Equal("한국어", service.AvailableLanguages.Single(info => info.Code == "ko").NativeName);
    }

    [Fact]
    public void Get_returns_the_value_of_the_current_language()
    {
        var service = new LocalizationService(LoadCatalogs());

        Assert.Equal("All Channels", service.Get("Nav.AllChannels"));

        service.SetLanguage("fr");

        Assert.Equal("fr", service.CurrentLanguage);
        Assert.Equal("Toutes les chaînes", service.Get("Nav.AllChannels"));
    }

    [Fact]
    public void Existing_entries_update_in_place_and_notify()
    {
        var service = new LocalizationService(LoadCatalogs());
        var entry = service["Nav.AllChannels"];
        var changed = new List<string?>();
        ((INotifyPropertyChanged)entry).PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        service.SetLanguage("fr");

        Assert.Same(entry, service["Nav.AllChannels"]);
        Assert.Equal("Toutes les chaînes", entry.Value);
        Assert.Contains("Value", changed);
    }

    [Fact]
    public void LanguageChanged_is_raised_once_per_effective_switch()
    {
        var service = new LocalizationService(LoadCatalogs());
        var raised = 0;
        service.LanguageChanged += (_, _) => raised++;

        service.SetLanguage("fr");
        service.SetLanguage("fr");
        service.SetLanguage("en");

        Assert.Equal(2, raised);
    }

    [Fact]
    public void Missing_translation_falls_back_to_english_then_to_the_key()
    {
        var service = new LocalizationService(new[]
        {
            Catalog("en", ("Only.English", "English text")),
            Catalog("fr", ("Shared", "Partagé")),
        });

        service.SetLanguage("fr");

        Assert.Equal("Partagé", service.Get("Shared"));
        Assert.Equal("English text", service.Get("Only.English"));
        Assert.Equal("Unknown.Key", service.Get("Unknown.Key"));
    }

    [Fact]
    public void Unknown_language_is_rejected()
    {
        var service = new LocalizationService(LoadCatalogs());

        Assert.Throws<ArgumentException>(() => service.SetLanguage("zz"));
        Assert.Null(service.ResolveLanguageCode("zz"));
    }

    [Theory]
    [InlineData("pt", "pt-BR")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("es-MX", "es")]
    [InlineData("de-AT", "de")]
    [InlineData("it-CH", "it")]
    [InlineData("ru-RU", "ru")]
    [InlineData("uk-UA", "uk")]
    [InlineData("en-US", "en")]
    [InlineData("fr-CA", "fr")]
    [InlineData("zh", "zh-CN")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("zh-SG", "zh-CN")]
    [InlineData("zh-Hans", "zh-CN")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko-KR", "ko")]
    public void Regional_codes_resolve_to_an_available_catalog(string requested, string expected)
    {
        var service = new LocalizationService(LoadCatalogs());

        Assert.Equal(expected, service.ResolveLanguageCode(requested));
    }

    [Theory]
    [InlineData("zh-TW")]
    [InlineData("zh-HK")]
    [InlineData("zh-MO")]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hant-TW")]
    public void Traditional_Chinese_falls_back_to_english_instead_of_simplified(string requested)
    {
        var service = new LocalizationService(LoadCatalogs());

        Assert.Null(service.ResolveLanguageCode(requested));
        Assert.Equal("All Channels", service.Get("Nav.AllChannels"));
        Assert.Equal("en", service.CurrentLanguage);
    }

    [Fact]
    public void Switching_with_a_regional_code_uses_the_catalog_it_resolves_to()
    {
        var service = new LocalizationService(LoadCatalogs());

        service.SetLanguage("pt");

        Assert.Equal("pt-BR", service.CurrentLanguage);
        Assert.Equal("Português (Brasil)", service.CurrentLanguageInfo.NativeName);

        service.SetLanguage("es-MX");

        Assert.Equal("es", service.CurrentLanguage);

        service.SetLanguage("zh");

        Assert.Equal("zh-CN", service.CurrentLanguage);
        Assert.Equal("中文（简体）", service.CurrentLanguageInfo.NativeName);
    }

    [Fact]
    public void Fallback_language_is_required()
    {
        Assert.Throws<ArgumentException>(() =>
            new LocalizationService(new[] { Catalog("fr", ("A", "B")) }));
    }

    [Fact]
    public void Parse_rejects_malformed_json()
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            LanguageCatalogProvider.Parse("{ not json", "broken.json"));

        Assert.Contains("broken.json", exception.Message);
    }

    [Fact]
    public void Parse_rejects_a_catalog_without_strings()
    {
        const string json = """{ "language": { "code": "de" }, "strings": {} }""";

        Assert.Throws<InvalidDataException>(() => LanguageCatalogProvider.Parse(json, "de.json"));
    }

    [Fact]
    public void Parse_reads_metadata_and_strings()
    {
        const string json = """
            {
              "language": { "code": "es", "displayName": "Spanish", "nativeName": "Español" },
              "strings": { "Hello": "Hola" }
            }
            """;

        var catalog = LanguageCatalogProvider.Parse(json, "es.json");

        Assert.Equal("es", catalog.Info.Code);
        Assert.Equal("Español", catalog.Info.NativeName);
        Assert.Equal("Hola", catalog.Strings["Hello"]);
    }

    [Fact]
    public void Catalog_resources_are_embedded_with_the_expected_names()
    {
        var names = typeof(AppInfo).Assembly.GetManifestResourceNames();

        Assert.Contains("TubeNest.Resources.Languages.en.json", names);
        Assert.Contains("TubeNest.Resources.Languages.fr.json", names);
        Assert.Contains("TubeNest.Resources.Languages.ar.json", names);
        Assert.Contains("TubeNest.Resources.Languages.it.json", names);
        Assert.Contains("TubeNest.Resources.Languages.de.json", names);
        Assert.Contains("TubeNest.Resources.Languages.es.json", names);
        Assert.Contains("TubeNest.Resources.Languages.pt-BR.json", names);
        Assert.Contains("TubeNest.Resources.Languages.ru.json", names);
        Assert.Contains("TubeNest.Resources.Languages.uk.json", names);
        Assert.Contains("TubeNest.Resources.Languages.ja.json", names);
        Assert.Contains("TubeNest.Resources.Languages.zh-CN.json", names);
        Assert.Contains("TubeNest.Resources.Languages.ko.json", names);
    }

    [Fact]
    public void A_catalog_and_one_registry_entry_are_enough_for_a_new_language()
    {
        var english = Catalog("en", ("Nav.AllChannels", "All Channels"), ("Only.English", "English only"));
        var french = Catalog("fr", ("Nav.AllChannels", "Toutes les chaînes"), ("Only.English", "Anglais seulement"));

        // Spanish is already in LanguageRegistry, so a catalog only supplies its code and names;
        // direction, plural rule and font hint come from the registry. No view, view model or
        // service change is needed.
        var spanish = new LanguageCatalog(
            new LanguageInfo("es", "Spanish", "Español"),
            new Dictionary<string, string>
            {
                ["Nav.AllChannels"] = "Todos los canales",
            });

        var service = new LocalizationService(new[] { english, french, spanish });

        Assert.Equal(new[] { "en", "es", "fr" }, service.AvailableLanguages.Select(info => info.Code));
        var metadata = service.AvailableLanguages.Single(info => info.Code == "es");
        Assert.Equal(LanguageDirection.LeftToRight, metadata.Direction);
        Assert.Equal("es", metadata.PluralRule);

        service.SetLanguage("es");

        Assert.Equal("Todos los canales", service.Get("Nav.AllChannels"));
        // A key missing from the new catalog still falls back to English.
        Assert.Equal("English only", service.Get("Only.English"));
    }

    [Fact]
    public void Parse_rejects_a_catalog_code_without_a_registry_entry()
    {
        const string json = """
            { "language": { "code": "zz" }, "strings": { "Hello": "Hi" } }
            """;

        var exception = Assert.Throws<InvalidDataException>(() =>
            LanguageCatalogProvider.Parse(json, "zz.json"));

        Assert.Contains("LanguageRegistry", exception.Message);
    }
}
