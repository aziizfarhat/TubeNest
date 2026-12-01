using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelManagerTests
{
    private const string ValidChannelId = "UCabcdefghijklmnopqrstuv";

    private sealed class ManagerContext : IDisposable
    {
        public ManagerContext(params Channel[] seed)
        {
            Library = TestData.CreateLibrary(seed);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Manager = new ChannelManager(Library, Catalog, Persistence, Avatars);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public ChannelLibrary Library { get; }

        public CategoryCatalog Catalog { get; } = TestData.CreateCatalog();

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public void Dispose()
        {
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static ChannelDraft Draft(
        string name = "Deep Field",
        string url = "https://www.youtube.com/@deepfield",
        string? handle = null,
        string? categoryId = null,
        string? description = null,
        string? notes = null,
        string? avatarSourcePath = null,
        bool removeAvatar = false) => new()
    {
        Name = name,
        Url = url,
        Handle = handle,
        CategoryId = categoryId,
        Description = description,
        Notes = notes,
        AvatarSourcePath = avatarSourcePath,
        RemoveAvatar = removeAvatar,
    };

    private static void WritePng(string path) =>
        File.WriteAllBytes(path, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 });

    [Fact]
    public async Task Create_stores_the_user_values_and_the_canonical_url()
    {
        using var context = new ManagerContext();

        var result = await context.Manager.CreateAsync(
            Draft(
                name: "  Deep Field  ",
                url: "youtube.com/@DeepField",
                handle: "@deepfield",
                categoryId: BuiltInCategories.ScienceId,
                description: " Space ",
                notes: " Watch the lenses "),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var channel = Assert.Single(context.Library);
        Assert.Same(channel, result.Channel);
        Assert.Equal("Deep Field", channel.Name);
        Assert.Equal("https://www.youtube.com/@DeepField", channel.Url);
        Assert.Equal("@deepfield", channel.Handle);
        Assert.Equal("Space", channel.Description);
        Assert.Equal("Watch the lenses", channel.CustomNotes);
        Assert.Equal(BuiltInCategories.ScienceId, channel.CategoryId);
        Assert.False(channel.IsSample);
        Assert.Null(channel.Metadata);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        var saved = Assert.Single(context.Store.Saved);
        Assert.Equal("Deep Field", Assert.Single(saved).Name);
    }

    [Fact]
    public async Task Create_appends_the_channel_to_the_personalized_order()
    {
        using var context = new ManagerContext(
            TestData.CreateChannel("First", sortOrder: 4),
            TestData.CreateChannel("Second", sortOrder: 9));

        var result = await context.Manager.CreateAsync(
            Draft(name: "Third", url: "https://www.youtube.com/@third"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(10, result.Channel!.SortOrder);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_channel_id()
    {
        using var context = new ManagerContext();
        var url = $"https://www.youtube.com/channel/{ValidChannelId}";

        var first = await context.Manager.CreateAsync(Draft(name: "First", url: url), TestContext.Current.CancellationToken);
        var second = await context.Manager.CreateAsync(Draft(name: "Second", url: url), TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.False(second.IsSuccess);
        Assert.Equal(ChannelValidationError.Duplicate, second.Error);
        Assert.Single(context.Library);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_normalized_url()
    {
        using var context = new ManagerContext();

        var first = await context.Manager.CreateAsync(
            Draft(name: "First", url: "https://www.youtube.com/@DeepField"),
            TestContext.Current.CancellationToken);
        var second = await context.Manager.CreateAsync(
            Draft(name: "Second", url: "youtube.com/@deepfield?si=tracking"),
            TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.False(second.IsSuccess);
        Assert.Equal(ChannelValidationError.Duplicate, second.Error);
    }

    [Fact]
    public async Task Sample_channels_do_not_block_creation()
    {
        var sample = TestData.CreateChannel("Sample");
        sample.Url = "https://www.youtube.com/@deepfield";
        sample.IsSample = true;
        using var context = new ManagerContext(sample);

        var result = await context.Manager.CreateAsync(
            Draft(name: "Real", url: "https://www.youtube.com/@deepfield"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, context.Library.Count);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        // The recording store keeps the raw in-memory snapshot; ChannelStore is the component
        // that filters samples out of channels.json (covered by ChannelStoreTests).
        var snapshot = context.Store.Saved[^1];
        Assert.Contains(snapshot, channel => !channel.IsSample && channel.Name == "Real");
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abcdefghijk", ChannelValidationError.UrlVideo)]
    [InlineData("https://youtu.be/abcdefghijk", ChannelValidationError.UrlShortLink)]
    [InlineData("https://www.youtube.com/playlist?list=PL123", ChannelValidationError.UrlPlaylist)]
    [InlineData("https://example.com/@handle", ChannelValidationError.UrlNotYouTube)]
    [InlineData("javascript:alert(1)", ChannelValidationError.UrlUnsupportedScheme)]
    [InlineData("https://www.youtube.com/@bad handle", ChannelValidationError.UrlInvalidHandle)]
    [InlineData("https://www.youtube.com/channel/UC123", ChannelValidationError.UrlInvalidChannelId)]
    [InlineData("", ChannelValidationError.UrlRequired)]
    public async Task Invalid_urls_are_refused_with_a_specific_reason(
        string url,
        ChannelValidationError expected)
    {
        using var context = new ManagerContext();

        var result = await context.Manager.CreateAsync(
            Draft(name: "Channel", url: url),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error);
        Assert.Empty(context.Library);
    }

    [Theory]
    [InlineData("", ChannelValidationError.NameRequired)]
    [InlineData("   ", ChannelValidationError.NameRequired)]
    [InlineData("bad handle", ChannelValidationError.InvalidHandle)]
    public async Task Name_and_handle_validation_is_reported_before_anything_changes(
        string nameOrHandle,
        ChannelValidationError expected)
    {
        using var context = new ManagerContext();
        var draft = expected == ChannelValidationError.InvalidHandle
            ? Draft(name: "Channel", handle: nameOrHandle)
            : Draft(name: nameOrHandle);

        var result = await context.Manager.CreateAsync(draft, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error);
        Assert.Empty(context.Library);
    }

    [Fact]
    public async Task A_name_longer_than_the_limit_is_refused()
    {
        using var context = new ManagerContext();
        var name = new string('a', ChannelManager.MaxNameLength + 1);

        var result = await context.Manager.CreateAsync(
            Draft(name: name),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.NameTooLong, result.Error);
    }

    [Fact]
    public async Task An_unknown_category_is_refused()
    {
        using var context = new ManagerContext();

        var result = await context.Manager.CreateAsync(
            Draft(categoryId: "custom-missing"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.CategoryNotFound, result.Error);
        Assert.Empty(context.Library);
    }

    [Fact]
    public async Task Editing_user_values_keeps_api_metadata_intact()
    {
        using var context = new ManagerContext();
        var channel = TestData.CreateChannel("Original", handle: "@original");
        channel.Url = "https://www.youtube.com/@original";
        channel.Metadata = new ChannelMetadata
        {
            Name = "API Name",
            Description = "From the API",
            RetrievedAt = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero),
        };
        context.Library.Add(channel);

        var result = await context.Manager.UpdateAsync(
            channel.Id,
            Draft(
                name: "My name",
                url: "https://www.youtube.com/@original",
                handle: "@edited",
                description: "My description",
                notes: "My notes"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("My name", channel.Name);
        Assert.Equal("@edited", channel.Handle);
        Assert.Equal("My description", channel.Description);
        Assert.Equal("My notes", channel.CustomNotes);
        Assert.Equal("API Name", channel.Metadata!.Name);
        Assert.Equal("From the API", channel.Metadata.Description);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        var saved = Assert.Single(context.Store.Saved[^1]);
        Assert.Equal("My name", saved.Name);
        Assert.Equal("API Name", saved.Metadata!.Name);
    }

    [Fact]
    public async Task Changing_the_url_clears_metadata_that_belongs_to_the_old_channel()
    {
        using var context = new ManagerContext();
        var channel = TestData.CreateChannel("Original", handle: "@original");
        channel.Url = "https://www.youtube.com/@original";
        channel.ChannelId = "UCabcdefghijklmnopqrstuv";
        channel.Metadata = new ChannelMetadata { Name = "Old API Name" };
        context.Library.Add(channel);

        var result = await context.Manager.UpdateAsync(
            channel.Id,
            Draft(name: "New", url: "https://www.youtube.com/@newchannel"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(channel.Metadata);
        Assert.Null(channel.ChannelId);
        Assert.Equal("https://www.youtube.com/@newchannel", channel.Url);
    }

    [Fact]
    public async Task Updating_the_same_url_never_reports_a_duplicate_of_itself()
    {
        using var context = new ManagerContext();
        var channel = TestData.CreateChannel("Original", handle: "@original");
        channel.Url = "https://www.youtube.com/@original";
        context.Library.Add(channel);

        var result = await context.Manager.UpdateAsync(
            channel.Id,
            Draft(name: "Renamed", url: "https://www.youtube.com/@original"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("Renamed", channel.Name);
    }

    [Fact]
    public async Task Editing_a_sample_channel_is_refused()
    {
        var sample = TestData.CreateChannel("Sample");
        sample.IsSample = true;
        using var context = new ManagerContext(sample);

        var result = await context.Manager.UpdateAsync(
            sample.Id,
            Draft(name: "Changed", url: sample.Url),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.SampleLocked, result.Error);
        Assert.Equal("Sample", sample.Name);
    }

    [Fact]
    public async Task Deleting_a_channel_removes_it_and_its_avatar()
    {
        using var context = new ManagerContext();
        var source = context.Temp.Combine("avatar.png");
        WritePng(source);

        var created = await context.Manager.CreateAsync(
            Draft(avatarSourcePath: source),
            TestContext.Current.CancellationToken);
        Assert.True(created.IsSuccess);
        var thumbnail = created.Channel!.ThumbnailPath;
        Assert.NotNull(thumbnail);
        Assert.True(File.Exists(context.Avatars.Resolve(thumbnail)));

        var deleted = await context.Manager.DeleteAsync(created.Channel.Id, TestContext.Current.CancellationToken);

        Assert.True(deleted.IsSuccess);
        Assert.Empty(context.Library);
        Assert.False(File.Exists(context.Avatars.Resolve(thumbnail)));

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Empty(context.Store.Saved[^1]);
    }

    [Fact]
    public async Task Deleting_a_sample_channel_is_refused()
    {
        var sample = TestData.CreateChannel("Sample");
        sample.IsSample = true;
        using var context = new ManagerContext(sample);

        var result = await context.Manager.DeleteAsync(sample.Id, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.SampleLocked, result.Error);
        Assert.Single(context.Library);
    }

    [Fact]
    public async Task Favorite_and_category_changes_are_saved()
    {
        using var context = new ManagerContext();
        var created = await context.Manager.CreateAsync(Draft(), TestContext.Current.CancellationToken);
        var id = created.Channel!.Id;

        var favorite = context.Manager.ToggleFavorite(id);
        Assert.True(favorite.IsSuccess);
        Assert.True(created.Channel.IsFavorite);

        var category = context.Manager.ChangeCategory(id, BuiltInCategories.ScienceId);
        Assert.True(category.IsSuccess);
        Assert.Equal(BuiltInCategories.ScienceId, created.Channel.CategoryId);

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);
        var saved = Assert.Single(context.Store.Saved[^1]);
        Assert.True(saved.IsFavorite);
        Assert.Equal(BuiltInCategories.ScienceId, saved.CategoryId);

        Assert.Equal(
            ChannelValidationError.CategoryNotFound,
            context.Manager.ChangeCategory(id, "custom-missing").Error);
    }

    [Fact]
    public async Task Favorite_and_category_changes_are_refused_for_samples()
    {
        var sample = TestData.CreateChannel("Sample");
        sample.IsSample = true;
        using var context = new ManagerContext(sample);

        Assert.Equal(
            ChannelValidationError.SampleLocked,
            context.Manager.ToggleFavorite(sample.Id).Error);
        Assert.Equal(
            ChannelValidationError.SampleLocked,
            context.Manager.ChangeCategory(sample.Id, BuiltInCategories.ScienceId).Error);
        Assert.False(sample.IsFavorite);
        Assert.Null(sample.CategoryId);
    }

    [Fact]
    public async Task A_rejected_avatar_import_leaves_the_library_unchanged()
    {
        using var context = new ManagerContext();
        var source = context.Temp.Combine("fake.png");
        File.WriteAllText(source, "not an image");

        var result = await context.Manager.CreateAsync(
            Draft(avatarSourcePath: source),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.AvatarNotAnImage, result.Error);
        Assert.Empty(context.Library);
        Assert.Empty(Directory.Exists(context.Avatars.AvatarDirectory)
            ? Directory.GetFiles(context.Avatars.AvatarDirectory)
            : Array.Empty<string>());
    }

    [Fact]
    public async Task Replacing_or_removing_an_avatar_updates_the_stored_path()
    {
        using var context = new ManagerContext();
        var first = context.Temp.Combine("first.png");
        var second = context.Temp.Combine("second.png");
        WritePng(first);
        WritePng(second);

        var created = await context.Manager.CreateAsync(
            Draft(avatarSourcePath: first),
            TestContext.Current.CancellationToken);
        var originalPath = created.Channel!.ThumbnailPath;

        var replaced = await context.Manager.UpdateAsync(
            created.Channel.Id,
            Draft(url: created.Channel.Url, avatarSourcePath: second),
            TestContext.Current.CancellationToken);
        Assert.True(replaced.IsSuccess);
        Assert.NotEqual(originalPath, created.Channel.ThumbnailPath);
        Assert.False(File.Exists(context.Avatars.Resolve(originalPath)));
        Assert.True(File.Exists(context.Avatars.Resolve(created.Channel.ThumbnailPath)));

        var removed = await context.Manager.UpdateAsync(
            created.Channel.Id,
            Draft(url: created.Channel.Url, removeAvatar: true),
            TestContext.Current.CancellationToken);
        Assert.True(removed.IsSuccess);
        Assert.Null(created.Channel.ThumbnailPath);
    }

    [Fact]
    public async Task A_real_file_store_round_trips_user_values_and_the_relative_avatar_path()
    {
        using var temp = new TempDirectory();
        var channelPath = temp.Combine("channels.json");
        var store = new ChannelStore(channelPath);
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();
        var avatars = new AvatarCache(temp.Path);
        var manager = new ChannelManager(library, TestData.CreateCatalog(), persistence, avatars);

        var source = temp.Combine("avatar.png");
        WritePng(source);

        var created = await manager.CreateAsync(
            Draft(
                name: "Deep Field",
                url: $"https://www.youtube.com/channel/{ValidChannelId}",
                handle: "@deepfield",
                categoryId: BuiltInCategories.ScienceId,
                description: "Space",
                notes: "Notes",
                avatarSourcePath: source),
            TestContext.Current.CancellationToken);
        await manager.FlushAsync(TestContext.Current.CancellationToken);

        Assert.True(created.IsSuccess);

        var reloaded = new ChannelStore(channelPath).Load();
        var channel = Assert.Single(reloaded!);
        Assert.Equal("Deep Field", channel.Name);
        Assert.Equal(ValidChannelId, channel.ChannelId);
        Assert.Equal("@deepfield", channel.Handle);
        Assert.Equal(BuiltInCategories.ScienceId, channel.CategoryId);
        Assert.Equal("Space", channel.Description);
        Assert.Equal("Notes", channel.CustomNotes);
        Assert.NotNull(channel.ThumbnailPath);
        Assert.StartsWith("avatars/", channel.ThumbnailPath, StringComparison.Ordinal);
        Assert.True(File.Exists(avatars.Resolve(channel.ThumbnailPath)));
        Assert.Null(channel.Metadata);
    }

    [Fact]
    public async Task Reorder_updates_the_global_rank_and_persists_one_snapshot()
    {
        var alpha = TestData.CreateChannel("Alpha", sortOrder: 0);
        var bravo = TestData.CreateChannel("Bravo", sortOrder: 1);
        var charlie = TestData.CreateChannel("Charlie", sortOrder: 2);
        using var context = new ManagerContext(alpha, bravo, charlie);

        var result = context.Manager.Reorder(
            charlie.Id,
            alpha.Id,
            placeAfter: false,
            new[] { alpha.Id, bravo.Id, charlie.Id });

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new[] { "Charlie", "Alpha", "Bravo" },
            ChannelOrdering.SortPersonalized(context.Library).Select(channel => channel.DisplayName));

        await context.Manager.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(context.Store.Saved);
        Assert.Equal(
            new[] { "Charlie", "Alpha", "Bravo" },
            saved.OrderBy(channel => channel.SortOrder).Select(channel => channel.DisplayName));
    }

    [Fact]
    public void Reorder_refuses_sample_channels_as_source_or_target()
    {
        var sample = TestData.CreateChannel("Sample", sortOrder: 1);
        sample.IsSample = true;
        var real = TestData.CreateChannel("Real", sortOrder: 0);
        using var context = new ManagerContext(real, sample);

        var asSource = context.Manager.Reorder(
            sample.Id, real.Id, placeAfter: false, new[] { real.Id, sample.Id });
        Assert.False(asSource.IsSuccess);
        Assert.Equal(ChannelValidationError.SampleLocked, asSource.Error);

        var asTarget = context.Manager.Reorder(
            real.Id, sample.Id, placeAfter: true, new[] { real.Id, sample.Id });
        Assert.False(asTarget.IsSuccess);
        Assert.Equal(ChannelValidationError.SampleLocked, asTarget.Error);
    }

    [Fact]
    public async Task Reorder_survives_a_real_store_round_trip()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        var alpha = TestData.CreateChannel("Alpha", sortOrder: 0);
        var bravo = TestData.CreateChannel("Bravo", sortOrder: 1);
        var charlie = TestData.CreateChannel("Charlie", sortOrder: 2);
        var library = TestData.CreateLibrary(alpha, bravo, charlie);
        var persistence = new ChannelLibraryPersistence(library, new ChannelStore(path));
        persistence.Activate();

        try
        {
            var manager = new ChannelManager(
                library,
                TestData.CreateCatalog(),
                persistence,
                new AvatarCache(temp.Path));

            var result = manager.Reorder(
                charlie.Id,
                alpha.Id,
                placeAfter: false,
                new[] { alpha.Id, bravo.Id, charlie.Id });

            Assert.True(result.IsSuccess);
            await manager.FlushAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            persistence.Dispose();
        }

        var reloaded = new ChannelStore(path).Load();
        Assert.NotNull(reloaded);
        Assert.Equal(
            new[] { "Charlie", "Alpha", "Bravo" },
            ChannelOrdering.SortPersonalized(reloaded!).Select(channel => channel.DisplayName));
    }
}
