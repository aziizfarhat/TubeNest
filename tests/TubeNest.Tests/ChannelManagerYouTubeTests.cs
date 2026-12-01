using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Covers the API-aware half of <see cref="ChannelManager"/>: storing resolved metadata on
/// create, duplicate detection by API channel ID, avatar download, and explicit refresh semantics
/// that import live values without touching user-owned fields. No test touches the network.
/// </summary>
public class ChannelManagerYouTubeTests
{
    private const string RealChannelId = "UCabcdefghijklmnopqrstuv";

    private sealed class Context : IDisposable
    {
        public Context(
            IYouTubeService? youtube = null,
            IAvatarDownloader? downloader = null,
            params Channel[] seed)
        {
            Library = TestData.CreateLibrary(seed);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Youtube = youtube as FakeYouTubeService;
            Manager = new ChannelManager(Library, Catalog, Persistence, Avatars, youtube, downloader);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public ChannelLibrary Library { get; }

        public CategoryCatalog Catalog { get; } = TestData.CreateCatalog();

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public FakeYouTubeService? Youtube { get; }

        public int ResolveCount => Youtube?.ResolveCount ?? 0;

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
        string? avatarSourcePath = null) => new()
    {
        Name = name,
        Url = url,
        Handle = handle,
        CategoryId = categoryId,
        Description = description,
        Notes = notes,
        AvatarSourcePath = avatarSourcePath,
    };

    private static ChannelMetadata Metadata(
        string? channelId = RealChannelId,
        string? name = "API Name",
        string? handle = "@apihandle",
        string? description = "API description",
        string? avatarUrl = "https://yt3.ggpht.com/a/avatar.png") => new()
    {
        ChannelId = channelId,
        Name = name,
        Handle = handle,
        Description = description,
        AvatarUrl = avatarUrl,
        CanonicalUrl = handle is not null
            ? "https://www.youtube.com/" + handle
            : "https://www.youtube.com/channel/" + channelId,
        RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
    };

    private static FakeYouTubeService YoutubeWith(params ChannelMetadata[] metadata)
    {
        var index = 0;
        return new FakeYouTubeService(_ => metadata[Math.Min(index++, metadata.Length - 1)]);
    }

    private static FakeYouTubeService Failing(YouTubeApiFailure failure) =>
        new(_ => throw new YouTubeApiException(failure, "generic failure"));

    private static Channel ExistingChannel(
        string name = "Existing",
        string url = "https://www.youtube.com/user/legacy",
        string? channelId = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Url = url,
        ChannelId = channelId,
        CategoryId = BuiltInCategories.ScienceId,
        DateAdded = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        SortOrder = 0,
    };

    private static void WritePng(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 });
    }

    [Fact]
    public async Task Create_with_metadata_stores_the_api_id_and_downloads_the_avatar()
    {
        var metadata = Metadata();
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(downloader: downloader);

        var result = await context.Manager.CreateAsync(Draft(url: "https://www.youtube.com/user/legacy"), metadata);

        Assert.True(result.IsSuccess);
        var channel = Assert.Single(context.Library);
        Assert.Equal(RealChannelId, channel.ChannelId);
        Assert.Same(metadata, channel.Metadata);
        Assert.Equal("Deep Field", channel.Name);
        Assert.Equal("@apihandle", channel.Handle);
        Assert.Equal("avatars/remote-test.png", channel.ThumbnailPath);
        Assert.True(channel.IsAvatarAutomatic);
        Assert.Equal(1, downloader.DownloadCount);
        Assert.Equal(metadata.AvatarUrl, downloader.LastUrl);
    }

    [Fact]
    public async Task Create_without_metadata_keeps_the_manual_values()
    {
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(downloader: downloader);

        var result = await context.Manager.CreateAsync(Draft());

        Assert.True(result.IsSuccess);
        var channel = Assert.Single(context.Library);
        Assert.Null(channel.ChannelId);
        Assert.Null(channel.Metadata);
        Assert.Null(channel.ThumbnailPath);
        Assert.Equal(0, downloader.DownloadCount);
    }

    [Fact]
    public async Task Create_with_a_local_avatar_does_not_download_the_api_avatar()
    {
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(downloader: downloader);
        var imagePath = Path.Combine(context.Temp.Path, "picked.png");
        WritePng(imagePath);

        var result = await context.Manager.CreateAsync(
            Draft(avatarSourcePath: imagePath),
            Metadata());

        Assert.True(result.IsSuccess);
        var channel = Assert.Single(context.Library);
        Assert.False(channel.IsAvatarAutomatic);
        Assert.StartsWith("avatars/", channel.ThumbnailPath);
        Assert.Equal(0, downloader.DownloadCount);
        Assert.NotNull(channel.Metadata);
    }

    [Fact]
    public async Task Create_uses_the_api_channel_id_for_duplicate_detection()
    {
        var existing = ExistingChannel("Already Here", "https://www.youtube.com/@unrelated", RealChannelId);
        using var context = new Context(YoutubeWith(Metadata()), downloader: null, existing);

        var result = await context.Manager.CreateAsync(
            Draft(name: "New Name", url: "https://www.youtube.com/@other"),
            Metadata());

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.Duplicate, result.Error);
        Assert.Equal("Already Here", result.ExistingChannelName);
        Assert.Single(context.Library);
    }

    private static async Task<ChannelSaveResult> RefreshAsync(Context context, Guid id)
    {
        var prepared = await context.Manager.PrepareRefreshAsync(id);
        Assert.True(prepared.IsSuccess, prepared.Error.ToString());
        Assert.NotNull(prepared.Preview);
        return await context.Manager.ApplyRefreshAsync(prepared.Preview!);
    }

    [Fact]
    public async Task Prepare_refresh_resolves_once_without_writing_or_downloading()
    {
        var existing = ExistingChannel("My Name", "https://www.youtube.com/user/legacy");
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(YoutubeWith(Metadata()), downloader, existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.True(prepared.IsSuccess);
        Assert.NotNull(prepared.Preview);
        Assert.True(prepared.Preview!.HasChanges);
        Assert.Equal(1, context.ResolveCount);
        Assert.Equal(0, downloader.DownloadCount);
        Assert.Empty(context.Store.Saved);
        Assert.Equal("My Name", existing.Name);
        Assert.Null(existing.Metadata);
        Assert.Null(existing.ThumbnailPath);
    }

    [Fact]
    public async Task Prepare_refresh_lists_exactly_the_existing_values_that_change()
    {
        var existing = ExistingChannel("My Name", "https://www.youtube.com/user/legacy", "UColdchannelid0000000");
        existing.Description = "My description";
        existing.Handle = "@oldhandle";
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.True(prepared.IsSuccess);
        var changes = prepared.Preview!.Changes;
        Assert.Equal(
            new[]
            {
                ChannelRefreshField.Name,
                ChannelRefreshField.Description,
                ChannelRefreshField.Handle,
                ChannelRefreshField.ChannelId,
            },
            changes.Select(change => change.Field));
        Assert.Equal("My Name", changes[0].CurrentValue);
        Assert.Equal("API Name", changes[0].NewValue);
        Assert.Equal("My description", changes[1].CurrentValue);
        Assert.Equal("API description", changes[1].NewValue);
        Assert.Equal("@oldhandle", changes[2].CurrentValue);
        Assert.Equal("@apihandle", changes[2].NewValue);
        Assert.Equal("UColdchannelid0000000", changes[3].CurrentValue);
    }

    [Fact]
    public async Task Prepare_refresh_ignores_identical_values_and_fills_of_empty_fields()
    {
        var existing = ExistingChannel("API Name", "https://www.youtube.com/@apihandle");
        existing.Description = null;
        existing.Handle = null;
        existing.ChannelId = null;
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.True(prepared.IsSuccess);
        Assert.False(prepared.Preview!.HasChanges);
        Assert.Empty(prepared.Preview.Changes);
    }

    [Fact]
    public async Task Refresh_imports_api_values_and_preserves_user_owned_fields()
    {
        var existing = ExistingChannel("My Name", "https://www.youtube.com/user/legacy");
        existing.Description = "My description";
        existing.CustomNotes = "My notes";
        existing.IsFavorite = true;
        existing.Handle = null;
        var metadata = Metadata();
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(YoutubeWith(metadata), downloader, existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsPartial);
        Assert.Same(metadata, existing.Metadata);
        Assert.Equal(RealChannelId, existing.ChannelId);
        Assert.Equal("API Name", existing.Name);
        Assert.Equal("API description", existing.Description);
        Assert.Equal("My notes", existing.CustomNotes);
        Assert.Equal(BuiltInCategories.ScienceId, existing.CategoryId);
        Assert.True(existing.IsFavorite);
        Assert.Equal(0, existing.SortOrder);
        Assert.Equal("https://www.youtube.com/user/legacy", existing.Url);
        Assert.Equal("@apihandle", existing.Handle);
        Assert.Equal("avatars/remote-test.png", existing.ThumbnailPath);
        Assert.True(existing.IsAvatarAutomatic);
        Assert.Equal(1, context.ResolveCount);
    }

    [Fact]
    public async Task Apply_refresh_reuses_the_prepared_metadata_without_a_second_api_call()
    {
        var existing = ExistingChannel();
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), existing);
        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        var result = await context.Manager.ApplyRefreshAsync(prepared.Preview!);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, context.ResolveCount);
        Assert.Equal("API Name", existing.Name);
    }

    [Fact]
    public async Task Refresh_persists_the_imported_metadata()
    {
        var existing = ExistingChannel();
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(context.Store.Saved);
        var stored = Assert.Single(saved);
        Assert.Equal("API Name", stored.Name);
        Assert.Equal("API description", stored.Description);
        Assert.Equal(RealChannelId, stored.ChannelId);
        Assert.Equal("@apihandle", stored.Handle);
        Assert.Equal("avatars/remote-test.png", stored.ThumbnailPath);
    }

    [Fact]
    public async Task Refresh_reports_partial_when_the_api_omits_metadata()
    {
        var existing = ExistingChannel();
        existing.Description = "My description";
        var metadata = new ChannelMetadata
        {
            RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
        };
        using var context = new Context(YoutubeWith(metadata), new FakeAvatarDownloader(), existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.True(result.IsPartial);
        Assert.Equal("Existing", existing.Name);
        Assert.Equal("My description", existing.Description);
        Assert.Null(existing.ChannelId);
        Assert.Null(existing.ThumbnailPath);
    }

    [Fact]
    public async Task Refresh_reports_partial_when_the_avatar_cannot_be_downloaded()
    {
        var existing = ExistingChannel();
        var downloader = new FakeAvatarDownloader
        {
            Result = AvatarDownloadResult.Fail(AvatarDownloadError.DownloadFailed),
        };
        using var context = new Context(YoutubeWith(Metadata()), downloader, existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.True(result.IsPartial);
        Assert.Null(existing.ThumbnailPath);
        Assert.Equal(1, downloader.DownloadCount);
    }

    [Fact]
    public async Task Refresh_never_replaces_a_user_chosen_avatar()
    {
        var existing = ExistingChannel();
        existing.ThumbnailPath = "avatars/user-picked.png";
        existing.IsAvatarAutomatic = false;
        var downloader = new FakeAvatarDownloader();
        using var context = new Context(YoutubeWith(Metadata()), downloader, existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsPartial);
        Assert.Equal("avatars/user-picked.png", existing.ThumbnailPath);
        Assert.False(existing.IsAvatarAutomatic);
        Assert.Equal(0, downloader.DownloadCount);
    }

    [Fact]
    public async Task Refresh_replaces_an_automatic_avatar_and_deletes_the_old_file()
    {
        var existing = ExistingChannel();
        existing.ThumbnailPath = "avatars/remote-old.png";
        existing.IsAvatarAutomatic = true;
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), existing);
        WritePng(context.Avatars.Resolve(existing.ThumbnailPath)!);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal("avatars/remote-test.png", existing.ThumbnailPath);
        Assert.True(existing.IsAvatarAutomatic);
        Assert.False(File.Exists(context.Avatars.Resolve("avatars/remote-old.png")));
    }

    [Fact]
    public async Task Refresh_keeps_the_current_avatar_when_the_download_fails()
    {
        var existing = ExistingChannel();
        existing.ThumbnailPath = "avatars/remote-old.png";
        existing.IsAvatarAutomatic = true;
        var downloader = new FakeAvatarDownloader
        {
            Result = AvatarDownloadResult.Fail(AvatarDownloadError.DownloadFailed),
        };
        using var context = new Context(YoutubeWith(Metadata()), downloader, existing);

        var result = await RefreshAsync(context, existing.Id);

        Assert.True(result.IsSuccess);
        Assert.True(result.IsPartial);
        Assert.Equal("avatars/remote-old.png", existing.ThumbnailPath);
        Assert.NotNull(existing.Metadata);
    }

    [Theory]
    [InlineData(YouTubeApiFailure.InvalidKey)]
    [InlineData(YouTubeApiFailure.ApiNotEnabled)]
    [InlineData(YouTubeApiFailure.QuotaExceeded)]
    [InlineData(YouTubeApiFailure.ChannelNotFound)]
    [InlineData(YouTubeApiFailure.UnsupportedUrl)]
    [InlineData(YouTubeApiFailure.Timeout)]
    [InlineData(YouTubeApiFailure.NetworkFailure)]
    [InlineData(YouTubeApiFailure.UnexpectedResponse)]
    public async Task Refresh_reports_each_api_failure_without_touching_the_channel(YouTubeApiFailure failure)
    {
        var existing = ExistingChannel("My Name", "https://www.youtube.com/@deepfield");
        var before = new ChannelMetadata { Name = "Old" };
        existing.Metadata = before;
        using var context = new Context(Failing(failure), new FakeAvatarDownloader(), existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.False(prepared.IsSuccess);
        Assert.Equal(ChannelValidationError.MetadataFailed, prepared.Error);
        Assert.Equal(failure, prepared.YouTubeFailure);
        Assert.Same(before, existing.Metadata);
        Assert.Equal("My Name", existing.Name);
        Assert.Equal(1, context.ResolveCount);
        Assert.Empty(context.Store.Saved);
    }

    [Fact]
    public async Task Refresh_without_a_service_reports_not_configured()
    {
        var existing = ExistingChannel();
        using var context = new Context(youtube: null, downloader: null, existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.False(prepared.IsSuccess);
        Assert.Equal(ChannelValidationError.MetadataFailed, prepared.Error);
        Assert.Equal(YouTubeApiFailure.NotConfigured, prepared.YouTubeFailure);
    }

    [Fact]
    public async Task Refresh_without_a_stored_key_reports_not_configured()
    {
        var existing = ExistingChannel();
        var youtube = new FakeYouTubeService(isConfigured: false);
        using var context = new Context(youtube, new FakeAvatarDownloader(), existing);

        var prepared = await context.Manager.PrepareRefreshAsync(existing.Id);

        Assert.False(prepared.IsSuccess);
        Assert.Equal(YouTubeApiFailure.NotConfigured, prepared.YouTubeFailure);
        Assert.Equal(0, youtube.ResolveCount);
    }

    [Fact]
    public async Task Refresh_rejects_a_sample_channel()
    {
        var sample = ExistingChannel("Sample");
        sample.IsSample = true;
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader(), sample);

        var prepared = await context.Manager.PrepareRefreshAsync(sample.Id);

        Assert.False(prepared.IsSuccess);
        Assert.Equal(ChannelValidationError.SampleLocked, prepared.Error);
        Assert.Null(sample.Metadata);
        Assert.Equal(0, context.ResolveCount);
    }

    [Fact]
    public async Task Refresh_returns_not_found_for_an_unknown_id()
    {
        using var context = new Context(YoutubeWith(Metadata()), new FakeAvatarDownloader());

        var prepared = await context.Manager.PrepareRefreshAsync(Guid.NewGuid());

        Assert.False(prepared.IsSuccess);
        Assert.Equal(ChannelValidationError.NotFound, prepared.Error);
        Assert.Equal(0, context.ResolveCount);
    }
}
