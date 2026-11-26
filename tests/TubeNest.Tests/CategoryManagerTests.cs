using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class CategoryManagerTests
{
    private sealed class Context
    {
        public Context()
        {
            Library = new ChannelLibrary();
            Catalog = TestData.CreateCatalog();
            Store = new FakeCategoryStore();
            ChannelStore = new FakeChannelStore();
            ChannelPersistence = new ChannelLibraryPersistence(Library, ChannelStore);
            Manager = new CategoryManager(
                Catalog,
                Library,
                Store,
                ChannelPersistence,
                new[] { "en", "fr" });
        }

        public ChannelLibrary Library { get; }

        public CategoryCatalog Catalog { get; }

        public FakeCategoryStore Store { get; }

        public FakeChannelStore ChannelStore { get; }

        public ChannelLibraryPersistence ChannelPersistence { get; }

        public CategoryManager Manager { get; }
    }

    private static CategoryDraft Draft(string name = "Photography") => new()
    {
        BaseName = name,
        Icon = "tag",
        Color = "#aabbcc",
        Translations = new Dictionary<string, string>
        {
            ["fr"] = "Photographie",
        },
    };

    [Fact]
    public async Task Create_appends_a_custom_category_with_a_stable_id_and_persists_it()
    {
        var context = new Context();

        var result = context.Manager.Create(Draft());

        Assert.True(result.IsValid);

        var category = context.Catalog.Categories[^1];
        Assert.StartsWith(CategoryManager.CustomIdPrefix, category.Id);
        Assert.Equal("Photography", category.BaseName);
        Assert.Equal("#AABBCC", category.Color);
        Assert.Equal("tag", category.Icon);
        Assert.False(category.IsBuiltIn);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(context.Store.Saved);
        Assert.Equal(context.Catalog.Categories.Select(item => item.Id), saved.CategoryOrder);
        Assert.Single(saved.CustomCategories);
        Assert.Equal(category.Id, saved.CustomCategories[0].Id);
    }

    [Fact]
    public void Create_rejects_an_invalid_draft_without_touching_the_catalog()
    {
        var context = new Context();
        var before = context.Catalog.Categories.Count;

        var result = context.Manager.Create(Draft("gaming"));

        Assert.Equal(CategoryValidationError.NameDuplicate, result.Error);
        Assert.Equal(before, context.Catalog.Categories.Count);
        Assert.Equal(0, context.Store.SaveCount);
    }

    [Fact]
    public void Create_drops_translations_for_languages_the_application_cannot_display()
    {
        var context = new Context();
        var draft = Draft();
        draft.Translations["de"] = "Fotografie";

        Assert.True(context.Manager.Create(draft).IsValid);

        var category = context.Catalog.Categories[^1];
        Assert.True(category.Translations.ContainsKey("fr"));
        Assert.False(category.Translations.ContainsKey("de"));
    }

    [Fact]
    public async Task Update_renames_a_custom_category_without_changing_its_id()
    {
        var context = new Context();
        context.Manager.Create(Draft());
        var created = context.Catalog.Categories[^1];
        var id = created.Id;

        var draft = Draft("Cameras");
        draft.Color = "#123456";
        var result = context.Manager.Update(id, draft);

        Assert.True(result.IsValid);
        Assert.Equal(id, created.Id);
        Assert.Equal("Cameras", created.BaseName);
        Assert.Equal("#123456", created.Color);
        Assert.Equal("Cameras", created.GetDisplayName("en"));
        Assert.Equal("Photographie", created.GetDisplayName("fr"));

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Cameras", context.Store.Saved[^1].CustomCategories.Single().BaseName);
    }

    [Fact]
    public void Update_rejects_built_in_categories()
    {
        var context = new Context();

        var result = context.Manager.Update(
            BuiltInCategories.GamingId,
            Draft("Not gaming"));

        Assert.Equal(CategoryValidationError.BuiltInNotEditable, result.Error);
        Assert.Equal("Gaming", context.Catalog.FindById(BuiltInCategories.GamingId)!.BaseName);
        Assert.Equal(0, context.Store.SaveCount);
    }

    [Fact]
    public void Update_reports_an_unknown_category()
    {
        var context = new Context();

        var result = context.Manager.Update("missing", Draft());

        Assert.Equal(CategoryValidationError.NotFound, result.Error);
    }

    [Fact]
    public async Task Delete_moves_channels_to_the_chosen_category_without_deleting_them()
    {
        var context = new Context();
        context.Manager.Create(Draft());
        var category = context.Catalog.Categories[^1];
        var alpha = TestData.CreateChannel("Alpha", category.Id);
        var beta = TestData.CreateChannel("Beta", category.Id);
        context.Library.Add(alpha);
        context.Library.Add(beta);

        Assert.Equal(2, context.Manager.CountChannels(category.Id));

        var result = context.Manager.Delete(category.Id, BuiltInCategories.ScienceId);

        Assert.True(result.IsValid);
        Assert.Null(context.Catalog.FindById(category.Id));
        Assert.Equal(BuiltInCategories.ScienceId, alpha.CategoryId);
        Assert.Equal(BuiltInCategories.ScienceId, beta.CategoryId);
        Assert.Equal(2, context.Library.Count);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        var channelSnapshot = context.ChannelStore.Saved[^1];
        Assert.All(channelSnapshot, channel => Assert.Equal(BuiltInCategories.ScienceId, channel.CategoryId));

        var categorySnapshot = context.Store.Saved[^1];
        Assert.DoesNotContain(category.Id, categorySnapshot.CategoryOrder);
        Assert.DoesNotContain(categorySnapshot.CustomCategories, item => item.Id == category.Id);
    }

    [Fact]
    public async Task Delete_can_move_channels_to_uncategorized()
    {
        var context = new Context();
        context.Manager.Create(Draft());
        var category = context.Catalog.Categories[^1];
        var channel = TestData.CreateChannel("Alpha", category.Id);
        context.Library.Add(channel);

        var result = context.Manager.Delete(category.Id, reassignmentTargetId: null);

        Assert.True(result.IsValid);
        Assert.Null(channel.CategoryId);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Null(context.ChannelStore.Saved[^1].Single().CategoryId);
    }

    [Fact]
    public void Delete_rejects_a_target_that_is_the_deleted_category_itself()
    {
        var context = new Context();
        context.Manager.Create(Draft());
        var category = context.Catalog.Categories[^1];
        var channel = TestData.CreateChannel("Alpha", category.Id);
        context.Library.Add(channel);

        var result = context.Manager.Delete(category.Id, category.Id);

        Assert.Equal(CategoryValidationError.InvalidReassignment, result.Error);
        Assert.NotNull(context.Catalog.FindById(category.Id));
        Assert.Equal(category.Id, channel.CategoryId);
        Assert.Equal(0, context.ChannelStore.SaveCount);
    }

    [Fact]
    public void Delete_rejects_built_in_categories()
    {
        var context = new Context();

        var result = context.Manager.Delete(BuiltInCategories.GamingId, null);

        Assert.Equal(CategoryValidationError.BuiltInNotEditable, result.Error);
        Assert.NotNull(context.Catalog.FindById(BuiltInCategories.GamingId));
    }

    [Fact]
    public async Task Move_reorders_built_in_and_custom_categories_together_and_persists_the_order()
    {
        var context = new Context();
        context.Manager.Create(Draft());
        var custom = context.Catalog.Categories[^1];

        var result = context.Manager.Move(custom.Id, 0);

        Assert.True(result.IsValid);
        Assert.Same(custom, context.Catalog.Categories[0]);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            context.Catalog.Categories.Select(item => item.Id),
            context.Store.Saved[^1].CategoryOrder);
    }

    [Fact]
    public void Moving_to_the_current_position_is_a_no_op_and_is_not_saved()
    {
        var context = new Context();
        var first = context.Catalog.Categories[0];

        var result = context.Manager.Move(first.Id, 0);

        Assert.True(result.IsValid);
        Assert.Equal(0, context.Store.SaveCount);
        Assert.Same(first, context.Catalog.Categories[0]);
    }

    [Fact]
    public void Move_reports_an_unknown_category()
    {
        var context = new Context();

        var result = context.Manager.Move("missing", 0);

        Assert.Equal(CategoryValidationError.NotFound, result.Error);
    }

    [Fact]
    public async Task A_failed_write_is_exposed_without_throwing_at_the_caller()
    {
        var context = new Context();
        context.Store.SaveOverride = _ => Task.FromException(new IOException("disk full"));

        var result = context.Manager.Create(Draft());

        Assert.True(result.IsValid);
        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        Assert.IsType<IOException>(context.Manager.LastError);
    }
}
