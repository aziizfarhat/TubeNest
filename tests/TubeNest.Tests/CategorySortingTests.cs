using System.Globalization;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Pins the category sort: name modes compare the displayed localized names (culture-aware,
/// ignoring case and accents), Uncategorized always comes last, and the stored manual order is
/// never modified by a view-only sort.
/// </summary>
public class CategorySortingTests
{
    private static Category Custom(
        string id,
        string baseName,
        int sortOrder,
        Dictionary<string, string>? translations = null) => new()
    {
        Id = id,
        BaseName = baseName,
        SortOrder = sortOrder,
        Translations = translations ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
    };

    private static Category BuiltIn(string id, int sortOrder)
    {
        var category = BuiltInCategories.Create().Single(candidate => candidate.Id == id);
        category.SortOrder = sortOrder;
        return category;
    }

    private static CategoryCatalog MixedCatalog() => new(new[]
    {
        Custom("custom-zebra", "Zèbre", 0),
        Custom("custom-apple", "apple", 1),
        Custom("custom-ecole", "École", 2),
        BuiltIn(BuiltInCategories.GamingId, 3),
        BuiltIn(BuiltInCategories.ScienceId, 4),
    });

    private static MainWindowViewModel Create(CategoryCatalog? catalog = null) =>
        TestData.CreateViewModel(catalog: catalog ?? MixedCatalog());

    private static string[] Names(MainWindowViewModel viewModel) =>
        viewModel.Categories.Where(item => !item.IsUncategorized)
            .Select(item => item.DisplayName)
            .ToArray();

    [Fact]
    public void Ascending_uses_displayed_names_and_ignores_case_and_accents()
    {
        using var viewModel = Create();

        viewModel.CategorySort = CategorySortOption.NameAscending;

        Assert.Equal(
            new[] { "apple", "École", "Gaming", "Science", "Zèbre" },
            Names(viewModel));
    }

    [Fact]
    public void Descending_is_the_reverse_of_ascending()
    {
        using var viewModel = Create();

        viewModel.CategorySort = CategorySortOption.NameDescending;

        Assert.Equal(
            new[] { "Zèbre", "Science", "Gaming", "École", "apple" },
            Names(viewModel));
    }

    [Fact]
    public void Personalized_keeps_the_stored_manual_order()
    {
        using var viewModel = Create();

        Assert.Equal(
            new[] { "Zèbre", "apple", "École", "Gaming", "Science" },
            Names(viewModel));
    }

    [Theory]
    [InlineData(CategorySortOption.Personalized)]
    [InlineData(CategorySortOption.NameAscending)]
    [InlineData(CategorySortOption.NameDescending)]
    public void Uncategorized_is_always_the_last_sidebar_entry(CategorySortOption option)
    {
        using var viewModel = Create();

        viewModel.CategorySort = option;

        Assert.True(viewModel.Categories[^1].IsUncategorized);
        Assert.Equal("Uncategorized", viewModel.Categories[^1].DisplayName);
    }

    [Theory]
    [InlineData(CategorySortOption.Personalized)]
    [InlineData(CategorySortOption.NameAscending)]
    [InlineData(CategorySortOption.NameDescending)]
    public void The_picker_matches_the_sidebar_order_and_ends_with_uncategorized(CategorySortOption option)
    {
        using var viewModel = Create();

        viewModel.CategorySort = option;
        var options = viewModel.CreateCategoryOptions();

        Assert.Equal(
            viewModel.Categories.Select(item => item.DisplayName),
            options.Select(optionItem => optionItem.Name));
        Assert.Null(options[^1].Id);
    }

    [Fact]
    public void The_channel_editor_picker_matches_the_sidebar_order()
    {
        using var viewModel = Create();
        viewModel.CategorySort = CategorySortOption.NameAscending;

        var editor = new ChannelEditorViewModel(
            TestData.CreateLocalization(),
            viewModel.OrderedCategories(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)),
            categorySort: viewModel.CategorySort);

        Assert.Equal(
            viewModel.CreateCategoryOptions().Select(option => option.Name),
            editor.Categories.Select(option => option.Name));
    }

    [Fact]
    public void A_language_change_re_sorts_by_the_new_displayed_names()
    {
        var catalog = new CategoryCatalog(new[]
        {
            Custom(
                "custom-a",
                "Zulu",
                sortOrder: 0,
                translations: new Dictionary<string, string> { ["fr"] = "Alpha" }),
            Custom(
                "custom-b",
                "Alpha",
                sortOrder: 1,
                translations: new Dictionary<string, string> { ["fr"] = "Zulu" }),
        });

        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(catalog: catalog, localization: localization);
        viewModel.CategorySort = CategorySortOption.NameAscending;

        Assert.Equal(new[] { "Alpha", "Zulu" }, Names(viewModel));
        Assert.Equal(
            new[] { "custom-b", "custom-a" },
            viewModel.Categories.Where(item => !item.IsUncategorized).Select(item => item.CategoryId));

        localization.SetLanguage("fr");

        Assert.Equal(new[] { "Alpha", "Zulu" }, Names(viewModel));
        Assert.Equal(
            new[] { "custom-a", "custom-b" },
            viewModel.Categories.Where(item => !item.IsUncategorized).Select(item => item.CategoryId));
    }

    [Fact]
    public void Dragging_is_only_enabled_in_personalized_order()
    {
        using var viewModel = Create();
        var localization = TestData.CreateLocalization();

        Assert.All(
            viewModel.Categories.Where(item => !item.IsUncategorized),
            item => Assert.True(item.CanReorder));

        viewModel.CategorySort = CategorySortOption.NameAscending;

        Assert.All(
            viewModel.Categories.Where(item => !item.IsUncategorized),
            item =>
            {
                Assert.False(item.CanReorder);
                Assert.Equal(localization.Get("Tooltip.ReorderCategoryDisabled"), item.ReorderTooltip);
            });

        viewModel.CategorySort = CategorySortOption.Personalized;

        Assert.All(
            viewModel.Categories.Where(item => !item.IsUncategorized),
            item => Assert.True(item.CanReorder));
    }

    [Fact]
    public void Switching_modes_never_changes_the_catalog_manual_order()
    {
        var catalog = MixedCatalog();
        var original = catalog.Categories.Select(category => category.Id).ToArray();
        using var viewModel = TestData.CreateViewModel(catalog: catalog);

        viewModel.CategorySort = CategorySortOption.NameAscending;
        viewModel.CategorySort = CategorySortOption.NameDescending;
        viewModel.CategorySort = CategorySortOption.Personalized;

        Assert.Equal(original, catalog.Categories.Select(category => category.Id));
        Assert.Equal(original, viewModel.OrderedCategories().Select(category => category.Id));
    }

    [Fact]
    public void Channel_sections_follow_the_same_category_order()
    {
        var catalog = MixedCatalog();
        var library = TestData.CreateLibrary(
            TestData.CreateChannel("Zebra channel", "custom-zebra", sortOrder: 0),
            TestData.CreateChannel("Apple channel", "custom-apple", sortOrder: 1),
            TestData.CreateChannel("Science channel", BuiltInCategories.ScienceId, sortOrder: 2));

        using var viewModel = TestData.CreateViewModel(library: library, catalog: catalog);
        viewModel.CategorySort = CategorySortOption.NameAscending;
        viewModel.SortOption = ChannelSortOption.Category;

        Assert.Equal(
            new[] { "apple", "Science", "Zèbre" },
            viewModel.VisibleGroups.Where(group => group.ShowHeader).Select(group => group.Title));
    }

    [Fact]
    public async Task The_sort_choice_survives_a_settings_round_trip_and_old_files_default_to_personalized()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(temp.Combine("settings.json"));

        await store.SaveAsync(
            new AppSettings { CategorySort = CategorySortOption.NameDescending },
            TestContext.Current.CancellationToken);

        Assert.Equal(
            CategorySortOption.NameDescending,
            new SettingsStore(store.Path).Load().CategorySort);

        var oldPath = temp.Combine("old.json");
        File.WriteAllText(oldPath, """{ "schemaVersion": 1, "language": "fr" }""");
        Assert.Equal(CategorySortOption.Personalized, new SettingsStore(oldPath).Load().CategorySort);

        var invalidPath = temp.Combine("invalid.json");
        File.WriteAllText(invalidPath, """{ "schemaVersion": 1, "categorySort": "sideways" }""");
        Assert.Equal(CategorySortOption.Personalized, new SettingsStore(invalidPath).Load().CategorySort);
    }

    [Fact]
    public void Ordering_falls_back_to_the_current_culture_for_an_unknown_language()
    {
        var categories = new[]
        {
            Custom("b", "Beta", 0),
            Custom("a", "Alpha", 1),
        };

        var ordered = CategoryOrdering.Order(
            categories,
            CategorySortOption.NameAscending,
            "not-a-real-culture");

        Assert.Equal(new[] { "a", "b" }, ordered.Select(category => category.Id));
    }
}
