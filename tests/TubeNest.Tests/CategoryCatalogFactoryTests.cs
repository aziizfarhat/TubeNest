using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class CategoryCatalogFactoryTests
{
    private static Category Custom(
        string id = "custom-1",
        string name = "Photography",
        string? icon = "tag",
        string? color = "#112233") => new()
    {
        Id = id,
        BaseName = name,
        Icon = icon,
        Color = color,
        Translations = new Dictionary<string, string>
        {
            ["fr"] = "Photographie",
        },
    };

    private static CategoryDocument DocumentWithOrder(
        IEnumerable<string> order,
        params Category[] custom) => new()
    {
        CategoryOrder = order.ToList(),
        CustomCategories = custom.ToList(),
    };

    [Fact]
    public void A_missing_document_uses_the_built_in_order_without_repair()
    {
        var result = CategoryCatalogFactory.Create(BuiltInCategories.Create(), null);

        Assert.False(result.Repaired);
        Assert.Equal(
            BuiltInCategories.Create().Select(category => category.Id),
            result.Catalog.Categories.Select(category => category.Id));
        Assert.All(result.Catalog.Categories, category => Assert.True(category.IsBuiltIn));
    }

    [Fact]
    public void A_stored_order_can_interleave_built_in_and_custom_categories()
    {
        var builtIns = BuiltInCategories.Create();
        var custom = Custom();
        var order = new[] { custom.Id }
            .Concat(builtIns.Select(category => category.Id));

        var result = CategoryCatalogFactory.Create(
            builtIns,
            DocumentWithOrder(order, custom));

        Assert.False(result.Repaired);
        Assert.Equal(custom.Id, result.Catalog.Categories[0].Id);
        Assert.Equal(builtIns.Count + 1, result.Catalog.Categories.Count);
        Assert.False(result.Catalog.Categories[0].IsBuiltIn);
        Assert.Equal("Photographie", result.Catalog.Categories[0].GetDisplayName("fr"));
    }

    [Fact]
    public void Unknown_and_duplicate_order_entries_are_removed_and_repaired()
    {
        var builtIns = BuiltInCategories.Create();
        var order = new List<string> { "unknown", BuiltInCategories.GamingId, BuiltInCategories.GamingId }
            .Concat(builtIns.Select(category => category.Id));

        var result = CategoryCatalogFactory.Create(builtIns, DocumentWithOrder(order));

        Assert.True(result.Repaired);
        Assert.DoesNotContain("unknown", result.Catalog.Categories.Select(category => category.Id));
        Assert.Single(result.Catalog.Categories, category => category.Id == BuiltInCategories.GamingId);
    }

    [Fact]
    public void Categories_missing_from_the_stored_order_are_appended()
    {
        var builtIns = BuiltInCategories.Create();

        var result = CategoryCatalogFactory.Create(
            builtIns,
            DocumentWithOrder(new[] { BuiltInCategories.ScienceId }));

        Assert.True(result.Repaired);
        Assert.Equal(BuiltInCategories.ScienceId, result.Catalog.Categories[0].Id);
        Assert.Equal(builtIns.Count, result.Catalog.Categories.Count);
    }

    [Fact]
    public void A_previous_version_document_gains_the_new_built_ins_after_the_last_built_in()
    {
        var current = BuiltInCategories.Create();
        var original = current.Take(20).ToArray();
        var custom = Custom("custom-after", "After");
        var storedOrder = original.Select(category => category.Id)
            .Append(custom.Id)
            .ToArray();

        var result = CategoryCatalogFactory.Create(
            current,
            DocumentWithOrder(storedOrder, custom));

        Assert.True(result.Repaired);

        var ids = result.Catalog.Categories.Select(category => category.Id).ToArray();
        var expected = original.Select(category => category.Id)
            .Concat(current.Skip(20).Select(category => category.Id))
            .Append(custom.Id)
            .ToArray();

        Assert.Equal(expected, ids);
        Assert.Equal(Enumerable.Range(0, 36), result.Catalog.Categories.Select(category => category.SortOrder));
    }

    [Fact]
    public void A_previous_version_document_reports_new_built_ins_without_moving_existing_custom_order()
    {
        var current = BuiltInCategories.Create();
        var original = current.Take(20).ToArray();
        var first = Custom("custom-first", "First");
        var second = Custom("custom-second", "Second");
        var storedOrder = new[] { first.Id }
            .Concat(original.Select(category => category.Id))
            .Append(second.Id)
            .ToArray();

        var result = CategoryCatalogFactory.Create(
            current,
            DocumentWithOrder(storedOrder, first, second));

        var ids = result.Catalog.Categories.Select(category => category.Id).ToArray();
        Assert.Equal(first.Id, ids[0]);
        Assert.Equal(second.Id, ids[^1]);
        Assert.Equal(current.Skip(20).Select(category => category.Id), ids.Skip(21).Take(15));
    }

    [Fact]
    public void Unusable_custom_entries_are_dropped_and_repaired()
    {
        var builtIns = BuiltInCategories.Create();
        var valid = Custom("custom-valid", "Valid");
        var nullEntry = (Category)null!;
        var blankName = Custom("custom-blank", "   ");
        var builtInCollision = Custom(BuiltInCategories.GamingId, "Collision");
        var duplicateId = Custom(valid.Id, "Duplicate");
        var unknownIcon = Custom("custom-icon", "Unknown icon", icon: "hologram");
        var invalidColor = Custom("custom-color", "Invalid color", color: "purple");
        var order = new[] { valid.Id, BuiltInCategories.GamingId }
            .Concat(builtIns.Select(category => category.Id));

        var result = CategoryCatalogFactory.Create(
            builtIns,
            DocumentWithOrder(
                order,
                valid,
                nullEntry,
                blankName,
                builtInCollision,
                duplicateId,
                unknownIcon,
                invalidColor));

        Assert.True(result.Repaired);

        var customIds = result.Catalog.Categories
            .Where(category => !category.IsBuiltIn)
            .Select(category => category.Id)
            .ToArray();

        Assert.Equal(new[] { "custom-valid", "custom-color", "custom-icon" }, customIds);

        var repairedIcon = result.Catalog.FindById("custom-icon")!;
        Assert.Null(repairedIcon.Icon);

        var repairedColor = result.Catalog.FindById("custom-color")!;
        Assert.Null(repairedColor.Color);
    }

    [Fact]
    public void Whitespace_translations_are_cleaned_and_flagged_as_repaired()
    {
        var custom = Custom();
        custom.Translations = new Dictionary<string, string>
        {
            ["fr"] = "  Photographie  ",
            ["en"] = "   ",
        };
        var order = new[] { custom.Id }
            .Concat(BuiltInCategories.Create().Select(category => category.Id));

        var result = CategoryCatalogFactory.Create(
            BuiltInCategories.Create(),
            DocumentWithOrder(order, custom));

        Assert.True(result.Repaired);
        var restored = result.Catalog.FindById(custom.Id)!;
        Assert.Equal("Photographie", restored.Translations["fr"]);
        Assert.False(restored.Translations.ContainsKey("en"));
    }

    [Fact]
    public void A_duplicate_custom_id_keeps_the_first_entry_and_flags_a_repair()
    {
        var builtIns = BuiltInCategories.Create();
        var first = Custom("custom-photo", "Photography");
        var duplicate = Custom("custom-photo", "Duplicate");
        duplicate.Color = "#445566";
        var order = new[] { first.Id }
            .Concat(builtIns.Select(category => category.Id));

        var result = CategoryCatalogFactory.Create(
            builtIns,
            DocumentWithOrder(order, first, duplicate));

        Assert.True(result.Repaired);
        Assert.Single(result.Catalog.Categories, category => category.Id == "custom-photo");
        Assert.Equal("Photography", result.Catalog.FindById("custom-photo")!.BaseName);
        Assert.Equal("#112233", result.Catalog.FindById("custom-photo")!.Color);
    }

    [Fact]
    public void New_built_ins_join_the_end_of_the_built_in_block_without_moving_existing_entries()
    {
        var builtIns = BuiltInCategories.Create();
        var oldBuiltIns = builtIns
            .Where(category => category.Id is not (BuiltInCategories.CookingId or BuiltInCategories.TutorialsId))
            .ToArray();
        var custom = Custom("custom-last", "Last custom");
        var order = oldBuiltIns.Select(category => category.Id).Concat(new[] { custom.Id });

        var result = CategoryCatalogFactory.Create(builtIns, DocumentWithOrder(order, custom));

        Assert.True(result.Repaired);
        var ids = result.Catalog.Categories.Select(category => category.Id).ToArray();
        Assert.Equal(oldBuiltIns.Select(category => category.Id), ids.Take(oldBuiltIns.Length));
        Assert.Equal(
            new[] { BuiltInCategories.CookingId, BuiltInCategories.TutorialsId },
            ids.Skip(oldBuiltIns.Length).Take(2));
        Assert.Equal(custom.Id, ids[^1]);
        Assert.Equal(builtIns.Count + 1, ids.Length);
    }

    [Fact]
    public void A_custom_category_may_keep_the_name_of_a_new_built_in()
    {
        var builtIns = BuiltInCategories.Create();
        var oldBuiltIns = builtIns
            .Where(category => category.Id is not (BuiltInCategories.CookingId or BuiltInCategories.TutorialsId));
        var custom = Custom("custom-cooking", "Cooking");
        custom.Translations["fr"] = "Cuisine";
        var order = oldBuiltIns.Select(category => category.Id).Concat(new[] { custom.Id });

        var result = CategoryCatalogFactory.Create(builtIns, DocumentWithOrder(order, custom));

        // The custom entry is never merged or deleted; both remain addressable by their own ID.
        Assert.NotNull(result.Catalog.FindById(BuiltInCategories.CookingId));
        Assert.NotNull(result.Catalog.FindById("custom-cooking"));
        Assert.Equal("Cooking", result.Catalog.FindById(BuiltInCategories.CookingId)!.GetDisplayName("en"));
        Assert.Equal("Cooking", result.Catalog.FindById("custom-cooking")!.GetDisplayName("en"));
    }

    [Fact]
    public void A_stored_flag_cannot_turn_a_built_in_into_an_editable_category()
    {
        var builtIns = BuiltInCategories.Create();
        builtIns[0].IsBuiltIn = false;

        var result = CategoryCatalogFactory.Create(builtIns, null);

        Assert.All(result.Catalog.Categories, category => Assert.True(category.IsBuiltIn));
    }
}
