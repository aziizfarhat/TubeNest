using TubeNest.Models;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class CategoryValidatorTests
{
    private static CategoryDraft Draft(
        string name = "Photography",
        string? icon = CategoryIcons.DefaultKey,
        string? color = "#6C5CE7") => new()
    {
        BaseName = name,
        Icon = icon,
        Color = color,
    };

    [Fact]
    public void Normalize_trims_names_and_translations_and_drops_blank_entries()
    {
        var draft = new CategoryDraft
        {
            BaseName = "  Photography  ",
            Icon = "  tag  ",
            Color = "  #aabbcc  ",
            Translations = new Dictionary<string, string>
            {
                ["fr"] = "  Photographie  ",
                ["en"] = "   ",
                ["de"] = "Fotografie",
            },
        };

        var normalized = CategoryValidator.Normalize(draft, new[] { "en", "fr" });

        Assert.Equal("Photography", normalized.BaseName);
        Assert.Equal("tag", normalized.Icon);
        Assert.Equal("#AABBCC", normalized.Color);
        Assert.Equal("Photographie", normalized.Translations["fr"]);
        Assert.False(normalized.Translations.ContainsKey("en"));
        Assert.False(normalized.Translations.ContainsKey("de"));
    }

    [Fact]
    public void Normalize_keeps_an_invalid_color_so_validation_can_report_it()
    {
        var normalized = CategoryValidator.Normalize(Draft(color: "purple"));

        Assert.Equal("purple", normalized.Color);
        Assert.Equal(
            CategoryValidationError.ColorInvalid,
            CategoryValidator.Validate(normalized, TestData.CreateCatalog()).Error);
    }

    [Fact]
    public void Normalize_keeps_an_unknown_icon_so_validation_can_report_it()
    {
        var normalized = CategoryValidator.Normalize(Draft(icon: "hologram"));

        Assert.Equal("hologram", normalized.Icon);
        Assert.Equal(
            CategoryValidationError.IconUnknown,
            CategoryValidator.Validate(normalized, TestData.CreateCatalog()).Error);
    }

    [Fact]
    public void A_valid_draft_is_accepted()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft()),
            TestData.CreateCatalog());

        Assert.True(result.IsValid);
        Assert.Equal(CategoryValidationError.None, result.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void The_name_is_mandatory(string name)
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft(name)),
            TestData.CreateCatalog());

        Assert.False(result.IsValid);
        Assert.Equal(CategoryValidationError.NameRequired, result.Error);
    }

    [Fact]
    public void The_name_is_limited_to_the_documented_length()
    {
        var normalized = CategoryValidator.Normalize(
            Draft(new string('a', CategoryValidator.MaxNameLength + 1)));

        var result = CategoryValidator.Validate(normalized, TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.NameTooLong, result.Error);
    }

    [Fact]
    public void A_translation_is_limited_to_the_documented_length()
    {
        var draft = Draft();
        draft.Translations["fr"] = new string('é', CategoryValidator.MaxNameLength + 1);

        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(draft),
            TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.TranslationTooLong, result.Error);
    }

    [Fact]
    public void A_name_cannot_repeat_another_category_case_insensitively()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft("gaming")),
            TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.NameDuplicate, result.Error);
    }

    [Fact]
    public void A_translation_cannot_repeat_another_category_name()
    {
        var draft = Draft("My topic");
        draft.Translations["fr"] = "Science";

        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(draft),
            TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.NameDuplicate, result.Error);
    }

    [Fact]
    public void Names_are_compared_without_accents()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft("Cuisiné")),
            TestData.CreateCatalog());

        // The French built-in name is "Cuisine"; the accent does not make it a different name.
        Assert.Equal(CategoryValidationError.NameDuplicate, result.Error);
    }

    [Fact]
    public void An_existing_name_that_collides_with_a_new_built_in_can_still_be_saved()
    {
        var catalog = TestData.CreateCatalog();
        var existing = new Category
        {
            Id = "custom-cooking",
            BaseName = "Cooking",
            Translations = new Dictionary<string, string> { ["fr"] = "Cuisine" },
        };
        Assert.True(catalog.Add(existing));

        var unchanged = CategoryValidator.Validate(
            CategoryValidator.Normalize(new CategoryDraft
            {
                BaseName = "Cooking",
                Translations = new Dictionary<string, string> { ["fr"] = "Cuisine" },
            }),
            catalog,
            excludeCategoryId: existing.Id);

        Assert.True(unchanged.IsValid, "A legacy collision must not make the category uneditable.");

        var renamed = CategoryValidator.Validate(
            CategoryValidator.Normalize(new CategoryDraft
            {
                BaseName = "Cooking",
                Translations = new Dictionary<string, string> { ["fr"] = "Tutoriels" },
            }),
            catalog,
            excludeCategoryId: existing.Id);

        Assert.Equal(CategoryValidationError.NameDuplicate, renamed.Error);
    }

    [Fact]
    public void The_category_being_edited_is_excluded_from_the_duplicate_check()
    {
        var catalog = TestData.CreateCatalog();
        var existing = new Category
        {
            Id = "custom-existing",
            BaseName = "Photography",
        };
        Assert.True(catalog.Add(existing));

        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft("Photography")),
            catalog,
            excludeCategoryId: existing.Id);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void An_invalid_color_is_rejected()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft(color: "#12345")),
            TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.ColorInvalid, result.Error);
    }

    [Fact]
    public void An_unknown_icon_is_rejected()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft(icon: "not-an-icon")),
            TestData.CreateCatalog());

        Assert.Equal(CategoryValidationError.IconUnknown, result.Error);
    }

    [Fact]
    public void A_draft_without_icon_or_color_is_valid()
    {
        var result = CategoryValidator.Validate(
            CategoryValidator.Normalize(Draft(icon: null, color: null)),
            TestData.CreateCatalog());

        Assert.True(result.IsValid);
    }
}
