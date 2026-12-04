using TubeNest.Infrastructure;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

public class LanguageRegistryTests
{
    [Fact]
    public void Every_embedded_catalog_resolves_to_a_registry_definition()
    {
        var catalogs = LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly);

        Assert.All(catalogs, catalog =>
        {
            var definition = LanguageRegistry.Find(catalog.Info.Code);
            Assert.NotNull(definition);
            Assert.Equal(definition!.Direction, catalog.Info.Direction);
            Assert.Equal(definition.PluralRuleId, catalog.Info.PluralRule);
        });
    }

    [Fact]
    public void Arabic_is_registered_as_right_to_left_with_the_arabic_plural_rule()
    {
        var arabic = LanguageRegistry.Find("ar");

        Assert.NotNull(arabic);
        Assert.Equal(LanguageDirection.RightToLeft, arabic!.Direction);
        Assert.Equal("ar", arabic.PluralRuleId);
        Assert.Equal("العربية", arabic.NativeName);
    }

    [Theory]
    [InlineData("fr-CA", "fr")]
    [InlineData("pt-BR", "pt")]
    [InlineData("zh-Hant", "zh")]
    [InlineData("ar-EG", "ar")]
    public void Region_qualified_codes_inherit_the_base_language(string code, string baseCode)
    {
        var definition = LanguageRegistry.Find(code);

        Assert.NotNull(definition);
        Assert.Equal(baseCode, definition!.Code);
    }

    [Theory]
    [InlineData("it", "Italiano", "it")]
    [InlineData("de", "Deutsch", "de")]
    [InlineData("es", "Español", "es")]
    [InlineData("pt-BR", "Português", "pt")]
    [InlineData("ru", "Русский", "ru")]
    [InlineData("uk", "Українська", "uk")]
    public void New_languages_are_left_to_right_with_their_own_plural_rule(
        string code,
        string nativeName,
        string pluralRule)
    {
        var definition = LanguageRegistry.Find(code);

        Assert.NotNull(definition);
        Assert.Equal(LanguageDirection.LeftToRight, definition!.Direction);
        Assert.Equal(nativeName, definition.NativeName);
        Assert.Equal(pluralRule, definition.PluralRuleId);
    }

    [Fact]
    public void Portuguese_has_a_default_regional_catalog()
    {
        Assert.Equal("pt-BR", LanguageRegistry.Find("pt")!.DefaultRegionalCode);
        Assert.Equal("pt-BR", LanguageRegistry.Find("pt-PT")!.DefaultRegionalCode);
    }

    [Fact]
    public void Scripts_that_need_a_fallback_family_declare_one()
    {
        Assert.Equal("Noto Sans Arabic", LanguageRegistry.FontFallbackFor("ar"));
        Assert.Equal("Noto Sans Arabic", LanguageRegistry.FontFallbackFor("ar-EG"));
        Assert.Equal("Yu Gothic UI", LanguageRegistry.FontFallbackFor("ja"));
        Assert.Equal("Microsoft YaHei UI", LanguageRegistry.FontFallbackFor("zh-Hant"));
        Assert.Equal("Malgun Gothic", LanguageRegistry.FontFallbackFor("ko"));
        Assert.Null(LanguageRegistry.FontFallbackFor("fr"));
    }

    [Fact]
    public void Unknown_codes_default_to_left_to_right_and_the_english_rule()
    {
        Assert.Null(LanguageRegistry.Find("zz"));
        Assert.Equal(LanguageDirection.LeftToRight, LanguageRegistry.DirectionFor("zz"));
        Assert.Equal("en", LanguageRegistry.PluralRuleFor("zz"));
    }
}
