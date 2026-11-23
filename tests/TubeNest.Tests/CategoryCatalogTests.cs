using TubeNest.Models;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class CategoryCatalogTests
{
    private static Category Build(string id, int sortOrder) => new()
    {
        Id = id,
        BaseName = id,
        SortOrder = sortOrder,
        IsBuiltIn = true,
    };

    [Fact]
    public void Categories_are_ordered_by_sort_order()
    {
        var catalog = new CategoryCatalog(new[]
        {
            Build("last", 20),
            Build("first", 1),
            Build("middle", 10),
        });

        Assert.Equal(
            new[] { "first", "middle", "last" },
            catalog.Categories.Select(category => category.Id));
    }

    [Fact]
    public void Ties_are_broken_by_id_for_a_stable_order()
    {
        var catalog = new CategoryCatalog(new[]
        {
            Build("zulu", 5),
            Build("alpha", 5),
        });

        Assert.Equal(new[] { "alpha", "zulu" }, catalog.Categories.Select(category => category.Id));
    }

    [Fact]
    public void FindById_returns_the_matching_category()
    {
        var catalog = new CategoryCatalog(new[] { Build("gaming", 0) });

        Assert.Equal("gaming", catalog.FindById("gaming")?.Id);
    }

    [Fact]
    public void FindById_returns_null_for_missing_or_empty_ids()
    {
        var catalog = new CategoryCatalog(new[] { Build("gaming", 0) });

        Assert.Null(catalog.FindById(null));
        Assert.Null(catalog.FindById(string.Empty));
        Assert.Null(catalog.FindById("   "));
        Assert.Null(catalog.FindById("unknown"));
    }

    [Fact]
    public void FindById_is_case_sensitive_because_ids_are_stable_keys()
    {
        var catalog = new CategoryCatalog(new[] { Build("gaming", 0) });

        Assert.Null(catalog.FindById("Gaming"));
    }

    [Fact]
    public void Constructor_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new CategoryCatalog(null!));
    }
}
