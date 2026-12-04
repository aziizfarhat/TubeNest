using System.Globalization;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

public class LocalizationFormatTests
{
    [Theory]
    [InlineData("en", 0, false)]
    [InlineData("en", 1, true)]
    [InlineData("en", 2, false)]
    [InlineData("fr", 0, true)]
    [InlineData("fr", 1, true)]
    [InlineData("fr", 2, false)]
    [InlineData("fr-CA", 0, true)]
    [InlineData(null, 1, true)]
    public void Plural_selection_follows_the_language(string? language, int count, bool singular)
    {
        Assert.Equal(singular, LocalizationPlural.IsSingular(language, count));
    }

    [Fact]
    public void Unknown_or_missing_culture_falls_back_to_invariant()
    {
        Assert.Equal(string.Empty, LocalizedFormat.CultureFor("@@@").Name);
        Assert.Equal(string.Empty, LocalizedFormat.CultureFor(null).Name);
        Assert.Equal("fr", LocalizedFormat.CultureFor("fr").TwoLetterISOLanguageName);
    }

    [Fact]
    public void Numbers_use_the_interface_language_culture()
    {
        var localization = TestData.CreateLocalization();

        Assert.Equal(
            string.Format(CultureInfo.GetCultureInfo("en"), "{0} channels", 1234),
            LocalizedFormat.Format(localization, "Count.Channels.Other", 1234));

        localization.SetLanguage("fr");

        Assert.Equal(
            string.Format(CultureInfo.GetCultureInfo("fr"), "{0} chaînes", 1234),
            LocalizedFormat.Format(localization, "Count.Channels.Other", 1234));
    }

    [Theory]
    [InlineData("en", 0, PluralCategory.Other)]
    [InlineData("en", 1, PluralCategory.One)]
    [InlineData("en", 2, PluralCategory.Other)]
    [InlineData("en", -1, PluralCategory.One)]
    public void English_uses_one_and_other(string rule, int count, PluralCategory expected) =>
        Assert.Equal(expected, PluralRules.Select(rule, count));

    [Theory]
    [InlineData("fr", 0, PluralCategory.One)]
    [InlineData("fr", 1, PluralCategory.One)]
    [InlineData("fr", 2, PluralCategory.Other)]
    [InlineData("fr", 1_000_000, PluralCategory.Many)]
    [InlineData("fr", 2_000_000, PluralCategory.Many)]
    [InlineData("fr", 1_000_001, PluralCategory.Other)]
    public void French_keeps_zero_singular_and_has_a_many_form(string rule, int count, PluralCategory expected) =>
        Assert.Equal(expected, PluralRules.Select(rule, count));

    [Theory]
    [InlineData(0, PluralCategory.Zero)]
    [InlineData(1, PluralCategory.One)]
    [InlineData(2, PluralCategory.Two)]
    [InlineData(3, PluralCategory.Few)]
    [InlineData(10, PluralCategory.Few)]
    [InlineData(11, PluralCategory.Many)]
    [InlineData(99, PluralCategory.Many)]
    [InlineData(100, PluralCategory.Other)]
    [InlineData(101, PluralCategory.Other)]
    [InlineData(102, PluralCategory.Other)]
    [InlineData(103, PluralCategory.Few)]
    [InlineData(111, PluralCategory.Many)]
    [InlineData(200, PluralCategory.Other)]
    [InlineData(201, PluralCategory.Other)]
    [InlineData(202, PluralCategory.Other)]
    public void Arabic_has_all_six_categories(int count, PluralCategory expected) =>
        Assert.Equal(expected, PluralRules.Select("ar", count));

    [Theory]
    [InlineData(1, PluralCategory.One)]
    [InlineData(2, PluralCategory.Few)]
    [InlineData(4, PluralCategory.Few)]
    [InlineData(5, PluralCategory.Many)]
    [InlineData(11, PluralCategory.Many)]
    [InlineData(14, PluralCategory.Many)]
    [InlineData(21, PluralCategory.One)]
    [InlineData(22, PluralCategory.Few)]
    [InlineData(25, PluralCategory.Many)]
    [InlineData(111, PluralCategory.Many)]
    [InlineData(112, PluralCategory.Many)]
    [InlineData(121, PluralCategory.One)]
    public void Russian_and_Ukrainian_use_one_few_many(int count, PluralCategory expected)
    {
        Assert.Equal(expected, PluralRules.Select("ru", count));
        Assert.Equal(expected, PluralRules.Select("uk", count));
    }

    [Theory]
    [InlineData("it", 1, PluralCategory.One)]
    [InlineData("it", 2, PluralCategory.Other)]
    [InlineData("es", 1, PluralCategory.One)]
    [InlineData("es", 1_000_000, PluralCategory.Many)]
    [InlineData("pt", 0, PluralCategory.One)]
    [InlineData("pt", 1, PluralCategory.One)]
    [InlineData("pt", 2, PluralCategory.Other)]
    public void Romance_languages_share_the_one_many_other_shape(
        string rule,
        int count,
        PluralCategory expected) =>
        Assert.Equal(expected, PluralRules.Select(rule, count));

    [Theory]
    [InlineData("ja")]
    [InlineData("zh")]
    [InlineData("ko")]
    public void East_asian_languages_always_use_other(string rule)
    {
        foreach (var count in new[] { 0, 1, 2, 3, 10, 11, 100 })
        {
            Assert.Equal(PluralCategory.Other, PluralRules.Select(rule, count));
        }
    }

    [Fact]
    public void Arabic_counted_strings_use_each_category()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("ar");

        Assert.Equal("لا توجد قنوات", localization.GetCounted("Count.Channels", 0));
        Assert.Equal("{0} قناة", localization.GetCounted("Count.Channels", 1));
        Assert.Equal("قناتان", localization.GetCounted("Count.Channels", 2));
        Assert.Equal("{0} قنوات", localization.GetCounted("Count.Channels", 3));
        Assert.Equal("{0} قناة", localization.GetCounted("Count.Channels", 11));
        Assert.Equal("{0} قناة", localization.GetCounted("Count.Channels", 100));
    }

    [Fact]
    public void Arabic_numbers_and_dates_follow_the_active_culture()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("ar");

        var culture = CultureInfo.GetCultureInfo("ar");
        var counted = LocalizedFormat.FormatCounted(localization, "Count.Channels", 1234);

        // The decision for this pass is to keep Western digits in Arabic UI numbers: the same
        // characters the user types into handles and URLs. The separators still follow 'ar'.
        Assert.Contains("1234", counted, StringComparison.Ordinal);
        Assert.DoesNotContain("١٢٣٤", counted, StringComparison.Ordinal);

        var exported = new DateTime(2026, 1, 2, 15, 4, 0, DateTimeKind.Utc);
        Assert.Equal(
            exported.ToString("g", culture),
            exported.ToString("g", LocalizedFormat.CultureFor(localization.CurrentLanguage)));
    }

    [Fact]
    public void Globalization_is_not_invariant_so_icu_cultures_are_available()
    {
        // InvariantGlobalization would make every culture behave like the invariant culture and
        // break Arabic plural/culture formatting on Linux; the project must keep ICU enabled.
        Assert.False(
            AppContext.TryGetSwitch("System.Globalization.Invariant", out var invariant) && invariant,
            "InvariantGlobalization must stay disabled.");

        var arabic = CultureInfo.GetCultureInfo("ar");
        Assert.NotEqual(CultureInfo.InvariantCulture, arabic);
        Assert.False(string.IsNullOrWhiteSpace(arabic.DateTimeFormat.ShortDatePattern));
    }

    [Fact]
    public void A_missing_variant_falls_back_to_other_then_to_english()
    {
        var english = new LanguageCatalog(
            new LanguageInfo("en", "English", "English"),
            new Dictionary<string, string>
            {
                ["Count.Channels.One"] = "{0} channel",
                ["Count.Channels.Other"] = "{0} channels",
            });
        var french = new LanguageCatalog(
            new LanguageInfo("fr", "French", "Français"),
            new Dictionary<string, string>
            {
                ["Count.Channels.Other"] = "{0} chaînes",
            });

        var service = new LocalizationService(new[] { english, french });

        service.SetLanguage("fr");

        // French has no .One, so the active language's .Other is used.
        Assert.Equal("{0} chaînes", service.GetCounted("Count.Channels", 1));
        // An entirely unknown base falls back to the key itself.
        Assert.Equal("Count.Missing", service.GetCounted("Count.Missing", 1));
    }
}