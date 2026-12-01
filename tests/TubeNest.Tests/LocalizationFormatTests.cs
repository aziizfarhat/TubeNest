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
}