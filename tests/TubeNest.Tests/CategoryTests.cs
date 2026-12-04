using TubeNest.Models;

namespace TubeNest.Tests;

public class CategoryTests
{
    private static Category WithTranslations(params (string Code, string Name)[] translations) => new()
    {
        Id = "custom",
        BaseName = "Base name",
        Translations = translations.ToDictionary(
            entry => entry.Code,
            entry => entry.Name,
            StringComparer.OrdinalIgnoreCase),
    };

    [Fact]
    public void Display_name_prefers_the_translation()
    {
        var category = WithTranslations(("en", "Science"), ("fr", "Science française"));

        Assert.Equal("Science", category.GetDisplayName("en"));
        Assert.Equal("Science française", category.GetDisplayName("fr"));
    }

    [Fact]
    public void Display_name_falls_back_to_the_base_name_when_the_translation_is_missing()
    {
        var category = WithTranslations(("en", "Science"));

        Assert.Equal("Base name", category.GetDisplayName("fr"));
    }

    [Fact]
    public void Display_name_falls_back_when_the_translation_is_blank()
    {
        var category = WithTranslations(("fr", "   "));

        Assert.Equal("Base name", category.GetDisplayName("fr"));
    }

    [Fact]
    public void Display_name_falls_back_when_no_language_is_given()
    {
        var category = WithTranslations(("en", "Science"));

        Assert.Equal("Base name", category.GetDisplayName(null));
        Assert.Equal("Base name", category.GetDisplayName("  "));
    }

    [Fact]
    public void Display_name_inherits_the_base_language_for_a_region_code()
    {
        var category = WithTranslations(("fr", "Science française"), ("en", "Science"));

        Assert.Equal("Science française", category.GetDisplayName("fr-CA"));
        Assert.Equal("Science", category.GetDisplayName("en-GB"));
        Assert.Equal("Science française", category.GetDisplayName("fr_CA"));
    }

    [Fact]
    public void An_exact_region_translation_wins_over_the_base_language()
    {
        var category = WithTranslations(
            ("fr", "Science française"),
            ("fr-CA", "Science canadienne"));

        Assert.Equal("Science canadienne", category.GetDisplayName("fr-CA"));
        Assert.Equal("Science française", category.GetDisplayName("fr-BE"));
    }

    [Fact]
    public void Translation_lookup_ignores_case()
    {
        var category = WithTranslations(("fr", "Science"));

        Assert.Equal("Science", category.GetDisplayName("FR"));
    }

    [Fact]
    public void New_categories_start_with_safe_defaults()
    {
        var category = new Category();

        Assert.Equal(string.Empty, category.Id);
        Assert.Equal(string.Empty, category.BaseName);
        Assert.NotNull(category.Translations);
        Assert.Empty(category.Translations);
        Assert.Null(category.Icon);
        Assert.Null(category.Color);
        Assert.False(category.IsBuiltIn);
    }
}
