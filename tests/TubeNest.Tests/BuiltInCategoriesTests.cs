using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class BuiltInCategoriesTests
{
    [Fact]
    public void Provides_the_twenty_built_in_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal(20, categories.Count);
        Assert.All(categories, category => Assert.True(category.IsBuiltIn));
    }

    [Fact]
    public void Cooking_and_tutorials_have_stable_ids_and_localized_names()
    {
        var categories = BuiltInCategories.Create();

        var cooking = categories.Single(category => category.Id == BuiltInCategories.CookingId);
        Assert.Equal("Cooking", cooking.GetDisplayName("en"));
        Assert.Equal("Cuisine", cooking.GetDisplayName("fr"));
        Assert.Equal("pot", cooking.Icon);

        var tutorials = categories.Single(category => category.Id == BuiltInCategories.TutorialsId);
        Assert.Equal("Tutorials", tutorials.GetDisplayName("en"));
        Assert.Equal("Tutoriels", tutorials.GetDisplayName("fr"));
        Assert.Equal("graduation", tutorials.Icon);
    }

    [Fact]
    public void Every_built_in_has_a_known_icon_and_a_distinct_palette_color()
    {
        var categories = BuiltInCategories.Create();

        Assert.All(categories, category => Assert.True(CategoryIcons.IsKnown(category.Icon), category.Id));
        Assert.All(categories, category => Assert.NotNull(category.Color));
        Assert.Equal(
            categories.Count,
            categories.Select(category => category.Color).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Identifiers_are_unique_and_never_empty()
    {
        var categories = BuiltInCategories.Create();
        var ids = categories.Select(category => category.Id).ToArray();

        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Sort_orders_are_contiguous_and_start_at_zero()
    {
        var sortOrders = BuiltInCategories.Create()
            .Select(category => category.SortOrder)
            .OrderBy(order => order)
            .ToArray();

        Assert.Equal(Enumerable.Range(0, sortOrders.Length), sortOrders);
    }

    [Fact]
    public void Every_category_is_translated_to_english_and_french()
    {
        foreach (var category in BuiltInCategories.Create())
        {
            Assert.False(string.IsNullOrWhiteSpace(category.GetDisplayName("en")), category.Id);
            Assert.False(string.IsNullOrWhiteSpace(category.GetDisplayName("fr")), category.Id);
        }
    }

    [Fact]
    public void French_names_are_actually_localized_for_known_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal("Histoire", categories.Single(c => c.Id == BuiltInCategories.HistoryId).GetDisplayName("fr"));
        Assert.Equal("Actualités", categories.Single(c => c.Id == BuiltInCategories.NewsId).GetDisplayName("fr"));
        Assert.Equal("Intelligence artificielle",
            categories.Single(c => c.Id == BuiltInCategories.ArtificialIntelligenceId).GetDisplayName("fr"));
    }
}
