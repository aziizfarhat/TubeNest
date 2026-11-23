using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class BuiltInCategoriesTests
{
    [Fact]
    public void Provides_the_eighteen_built_in_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal(18, categories.Count);
        Assert.All(categories, category => Assert.True(category.IsBuiltIn));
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
