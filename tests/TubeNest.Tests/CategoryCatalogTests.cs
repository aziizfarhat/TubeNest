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

    [Fact]
    public void Add_appends_the_category_and_raises_changed()
    {
        var catalog = new CategoryCatalog(new[] { Build("first", 0) });
        var changed = 0;
        catalog.Changed += (_, _) => changed++;

        var added = catalog.Add(new Category { Id = "second", BaseName = "Second" });

        Assert.True(added);
        Assert.Equal(new[] { "first", "second" }, catalog.Categories.Select(category => category.Id));
        Assert.Equal(1, catalog.Categories[1].SortOrder);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Add_rejects_blank_and_duplicate_ids()
    {
        var catalog = new CategoryCatalog(new[] { Build("first", 0) });

        Assert.False(catalog.Add(new Category { Id = "  ", BaseName = "Blank" }));
        Assert.False(catalog.Add(new Category { Id = "first", BaseName = "Duplicate" }));
        Assert.Single(catalog.Categories);
    }

    [Fact]
    public void Remove_deletes_the_category_and_compacts_the_sort_orders()
    {
        var catalog = new CategoryCatalog(new[]
        {
            Build("first", 0),
            Build("second", 1),
            Build("third", 2),
        });
        var changed = 0;
        catalog.Changed += (_, _) => changed++;

        var removed = catalog.Remove("second");

        Assert.True(removed);
        Assert.Equal(new[] { "first", "third" }, catalog.Categories.Select(category => category.Id));
        Assert.Equal(new[] { 0, 1 }, catalog.Categories.Select(category => category.SortOrder));
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Remove_reports_an_unknown_category()
    {
        var catalog = new CategoryCatalog(new[] { Build("first", 0) });

        Assert.False(catalog.Remove("missing"));
    }

    [Fact]
    public void Move_reorders_and_clamps_the_target_index()
    {
        var catalog = new CategoryCatalog(new[]
        {
            Build("first", 0),
            Build("second", 1),
            Build("third", 2),
        });

        Assert.True(catalog.Move("third", 0));
        Assert.Equal(new[] { "third", "first", "second" }, catalog.Categories.Select(category => category.Id));

        Assert.True(catalog.Move("third", 99));
        Assert.Equal(new[] { "first", "second", "third" }, catalog.Categories.Select(category => category.Id));
        Assert.Equal(new[] { 0, 1, 2 }, catalog.Categories.Select(category => category.SortOrder));
    }

    [Fact]
    public void Move_to_the_same_position_or_an_unknown_id_changes_nothing()
    {
        var catalog = new CategoryCatalog(new[] { Build("first", 0), Build("second", 1) });
        var changed = 0;
        catalog.Changed += (_, _) => changed++;

        Assert.False(catalog.Move("first", 0));
        Assert.False(catalog.Move("missing", 0));
        Assert.Equal(0, changed);
    }

    [Fact]
    public void NotifyChanged_announces_an_in_place_edit()
    {
        var catalog = new CategoryCatalog(new[] { Build("first", 0) });
        var changed = 0;
        catalog.Changed += (_, _) => changed++;

        catalog.NotifyChanged();

        Assert.Equal(1, changed);
    }
}
