using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

public class ChannelStoreTests
{
    [Fact]
    public async Task Round_trips_channels_including_the_virtual_uncategorized_id()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));
        var categorized = new Channel
        {
            Id = Guid.NewGuid(),
            ChannelId = "UC123",
            Name = "Deep Field Studios",
            Handle = "@deepfield",
            Url = "https://www.youtube.com/@deepfield",
            Description = "Space",
            CategoryId = BuiltInCategories.ScienceId,
            IsFavorite = true,
            SortOrder = 4,
            DateAdded = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero),
            CustomNotes = "Watch the series on lenses.",
            Metadata = new ChannelMetadata
            {
                ChannelId = "UC123",
                Name = "Deep Field",
                AvatarUrl = "https://example.test/avatar.jpg",
                RetrievedAt = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
            },
        };
        var uncategorized = new Channel
        {
            Id = Guid.NewGuid(),
            Name = "Kitchen Table Talks",
            Url = "https://www.youtube.com/@kitchentabletalks",
            CategoryId = null,
        };

        await store.SaveAsync(new[] { categorized, uncategorized }, TestContext.Current.CancellationToken);
        var loaded = new ChannelStore(store.Path).Load();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Count);

        var restored = loaded.Single(channel => channel.Id == categorized.Id);
        Assert.Equal("UC123", restored.ChannelId);
        Assert.Equal("Deep Field Studios", restored.Name);
        Assert.Equal(BuiltInCategories.ScienceId, restored.CategoryId);
        Assert.True(restored.IsFavorite);
        Assert.Equal(4, restored.SortOrder);
        Assert.Equal(categorized.DateAdded, restored.DateAdded);
        Assert.Equal("Watch the series on lenses.", restored.CustomNotes);
        Assert.Equal("https://example.test/avatar.jpg", restored.Metadata?.AvatarUrl);

        Assert.Null(loaded.Single(channel => channel.Id == uncategorized.Id).CategoryId);
        Assert.Equal("Kitchen Table Talks", loaded.Single(channel => channel.Id == uncategorized.Id).DisplayName);
    }

    [Fact]
    public void Missing_file_returns_null()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));

        Assert.Null(store.Load());
    }

    [Fact]
    public void An_existing_empty_library_is_not_null()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        File.WriteAllText(path, """{ "schemaVersion": 1, "channels": [] }""");

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Empty(loaded!);
    }

    [Fact]
    public void Invalid_json_returns_null_and_keeps_a_backup()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        File.WriteAllText(path, "not json at all");
        var store = new ChannelStore(path);

        Assert.Null(store.Load());
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
    }

    [Fact]
    public void Newer_schema_is_backed_up_and_treated_as_an_empty_library()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        File.WriteAllText(path, """{ "schemaVersion": 7, "channels": [ { "name": "Future" } ] }""");
        var store = new ChannelStore(path);

        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Empty(loaded!);
        Assert.Single(Directory.GetFiles(temp.Path, "*.newer-schema-*.bak"));
    }

    [Fact]
    public void Recoverable_entries_survive_a_partially_broken_document()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "channels": [
                null,
                { "id": "00000000-0000-0000-0000-000000000000", "name": "  Alpha  ", "url": " https://www.youtube.com/@alpha " },
                { "id": "00000000-0000-0000-0000-000000000000", "name": "Beta", "channelId": "UCBETA" },
                { "name": "   " }
              ]
            }
            """);

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Count);
        Assert.Equal("Alpha", loaded[0].Name);
        Assert.Equal("https://www.youtube.com/@alpha", loaded[0].Url);
        Assert.NotEqual(Guid.Empty, loaded[0].Id);
        Assert.NotEqual(loaded[0].Id, loaded[1].Id);
        Assert.Equal("https://www.youtube.com/channel/UCBETA", loaded[1].Url);
    }

    [Fact]
    public async Task The_file_stores_category_ids_and_a_schema_version_only()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));
        var channel = TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId);

        await store.SaveAsync(new[] { channel }, TestContext.Current.CancellationToken);

        var json = File.ReadAllText(store.Path);
        Assert.Contains("\"schemaVersion\": 2", json, StringComparison.Ordinal);
        Assert.Contains("\"categoryId\": \"science\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("baseName", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("displayName", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Development_sample_channels_are_never_written_to_disk()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));
        var sample = TestData.CreateChannel("Fictional sample");
        sample.IsSample = true;
        var real = TestData.CreateChannel("Real channel");

        await store.SaveAsync(new[] { sample, real }, TestContext.Current.CancellationToken);

        var json = File.ReadAllText(store.Path);
        Assert.DoesNotContain("Fictional sample", json, StringComparison.Ordinal);
        var loaded = new ChannelStore(store.Path).Load();
        Assert.Equal("Real channel", Assert.Single(loaded!).Name);
    }

    [Fact]
    public async Task The_relative_avatar_path_round_trips()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));
        var channel = TestData.CreateChannel("Alpha");
        channel.ThumbnailPath = "avatars/0123456789abcdef0123456789abcdef.png";

        await store.SaveAsync(new[] { channel }, TestContext.Current.CancellationToken);
        var restored = Assert.Single(new ChannelStore(store.Path).Load()!);

        Assert.Equal("avatars/0123456789abcdef0123456789abcdef.png", restored.ThumbnailPath);
        Assert.False(Path.IsPathRooted(restored.ThumbnailPath));
    }

    [Fact]
    public async Task User_values_and_api_metadata_survive_a_round_trip_separately()
    {
        using var temp = new TempDirectory();
        var store = new ChannelStore(temp.Combine("channels.json"));
        var channel = TestData.CreateChannel("My own name", handle: "@mine");
        channel.Url = "https://www.youtube.com/@mine";
        channel.Description = "My description";
        channel.CustomNotes = "My notes";
        channel.Metadata = new ChannelMetadata
        {
            Name = "API name",
            Handle = "@api",
            Description = "API description",
            RetrievedAt = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero),
        };

        await store.SaveAsync(new[] { channel }, TestContext.Current.CancellationToken);
        var restored = Assert.Single(new ChannelStore(store.Path).Load()!);

        Assert.Equal("My own name", restored.Name);
        Assert.Equal("My description", restored.Description);
        Assert.Equal("My notes", restored.CustomNotes);
        Assert.Equal("My own name", restored.DisplayName);

        Assert.NotNull(restored.Metadata);
        Assert.Equal("API name", restored.Metadata!.Name);
        Assert.Equal("API description", restored.Metadata.Description);
        Assert.Equal("@api", restored.Metadata.Handle);
        Assert.Equal(channel.Metadata.RetrievedAt, restored.Metadata.RetrievedAt);
    }

    [Fact]
    public void Unknown_properties_are_ignored()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "channels": [
                { "id": "11111111-1111-1111-1111-111111111111", "name": "Alpha", "url": "https://www.youtube.com/@alpha", "futureField": { "x": 1 } }
              ]
            }
            """);

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Equal("Alpha", loaded!.Single().Name);
    }
}
