using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Tests;

public class CategoryStoreTests
{
    [Fact]
    public async Task A_document_round_trips_through_the_file()
    {
        using var temp = new TempDirectory();
        var store = new CategoryStore(temp.Combine("categories.json"));

        var document = new CategoryDocument
        {
            CategoryOrder = new List<string> { "custom-1", "gaming" },
            CustomCategories = new List<Category>
            {
                new()
                {
                    Id = "custom-1",
                    BaseName = "Photography",
                    Icon = "tag",
                    Color = "#112233",
                    Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
                },
            },
        };

        await store.SaveAsync(document, TestContext.Current.CancellationToken);
        var restored = store.Load();

        Assert.NotNull(restored);
        Assert.Equal(CategoryStore.CurrentSchemaVersion, restored!.SchemaVersion);
        Assert.Equal(new[] { "custom-1", "gaming" }, restored.CategoryOrder);
        Assert.Single(restored.CustomCategories);
        Assert.Equal("Photographie", restored.CustomCategories[0].Translations["fr"]);
    }

    [Fact]
    public void A_missing_file_loads_as_null_without_a_backup()
    {
        using var temp = new TempDirectory();
        var store = new CategoryStore(temp.Combine("categories.json"));

        Assert.Null(store.Load());
        Assert.Empty(Directory.GetFiles(temp.Path));
    }

    [Fact]
    public void An_unreadable_file_loads_as_null_and_is_backed_up()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("categories.json");
        File.WriteAllText(path, "{ this is not json");

        var store = new CategoryStore(path);

        Assert.Null(store.Load());
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
        Assert.Equal("{ this is not json", File.ReadAllText(path));
    }

    [Fact]
    public void A_newer_schema_is_backed_up_and_ignored()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("categories.json");
        File.WriteAllText(
            path,
            $$"""{"schemaVersion": {{CategoryStore.CurrentSchemaVersion + 1}}, "categoryOrder": [], "customCategories": []}""");

        var store = new CategoryStore(path);

        Assert.Null(store.Load());
        Assert.Single(Directory.GetFiles(temp.Path, "*.newer-schema-*.bak"));
    }

    [Fact]
    public void Backup_copies_the_current_file_with_the_reason_in_its_name()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("categories.json");
        File.WriteAllText(path, "{}");
        var store = new CategoryStore(path);

        var backup = store.Backup("inconsistent");

        Assert.NotNull(backup);
        Assert.True(File.Exists(backup));
        Assert.Contains("inconsistent", Path.GetFileName(backup));
    }

    [Fact]
    public void Backup_is_a_no_op_when_there_is_no_file()
    {
        using var temp = new TempDirectory();
        var store = new CategoryStore(temp.Combine("categories.json"));

        Assert.Null(store.Backup("inconsistent"));
    }
}
