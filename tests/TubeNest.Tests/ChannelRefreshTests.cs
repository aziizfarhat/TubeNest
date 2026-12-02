using Avalonia.Media.Imaging;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Covers the shell half of metadata refresh: imported values reach the visible channel, success is
/// announced only after the operation, partial results warn, and success auto-dismisses.
/// </summary>
public class ChannelRefreshTests
{
    private const string RealChannelId = "UCabcdefghijklmnopqrstuv";

    private sealed class RecordingAvatarProvider : IAvatarImageProvider
    {
        public List<string?> RequestedPaths { get; } = new();

        public Bitmap? Get(string? relativePath)
        {
            RequestedPaths.Add(relativePath);
            return null;
        }
    }

    private sealed class Context : IDisposable
    {
        public Context(
            ChannelMetadata metadata,
            IAvatarDownloader? downloader = null,
            Func<string, ChannelMetadata>? resolve = null,
            Channel? channel = null)
        {
            Temp = new TempDirectory();
            Library = TestData.CreateLibrary(channel ?? TestData.CreateChannel("Old Name"));
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Youtube = new FakeYouTubeService(resolve ?? (_ => metadata));
            Downloader = downloader ?? new FakeAvatarDownloader();
            Manager = new ChannelManager(
                Library,
                TestData.CreateCatalog(),
                Persistence,
                new AvatarCache(Temp.Path),
                Youtube,
                Downloader);
            Scheduler = new FakeNotificationScheduler();
            Avatars = new RecordingAvatarProvider();
            ViewModel = TestData.CreateViewModel(
                Library,
                localization: Localization,
                channelManager: Manager,
                avatars: Avatars,
                notificationScheduler: Scheduler);
            ViewModel.ConfirmRefreshOverwrite = preview =>
            {
                Confirmations.Add(preview);
                return Task.FromResult(ConfirmResult);
            };
        }

        public TempDirectory Temp { get; }

        public FakeChannelStore Store { get; } = new();

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public FakeYouTubeService Youtube { get; }

        public IAvatarDownloader Downloader { get; }

        public int DownloadCount => Downloader is FakeAvatarDownloader fake ? fake.DownloadCount : -1;

        public ChannelManager Manager { get; }

        public FakeNotificationScheduler Scheduler { get; }

        public LocalizationService Localization { get; } = TestData.CreateLocalization();

        public RecordingAvatarProvider Avatars { get; }

        public MainWindowViewModel ViewModel { get; }

        public List<ChannelRefreshPreview> Confirmations { get; } = new();

        public bool ConfirmResult { get; set; } = true;

        public void SelectOnlyChannel() =>
            ViewModel.SelectedChannel = Assert.Single(ViewModel.VisibleChannels);

        public void Dispose()
        {
            ViewModel.Dispose();
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static ChannelMetadata Metadata() => new()
    {
        ChannelId = RealChannelId,
        Name = "API Name",
        Handle = "@apihandle",
        Description = "API description",
        AvatarUrl = "https://yt3.ggpht.com/a/avatar.png",
        CanonicalUrl = "https://www.youtube.com/@apihandle",
        RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
    };

    [Fact]
    public async Task Refresh_imports_metadata_updates_the_ui_and_auto_dismisses_success()
    {
        using var context = new Context(Metadata());
        var channel = Assert.Single(context.Library);
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Equal("API Name", channel.Name);
        Assert.Equal("API description", channel.Description);
        Assert.Equal(RealChannelId, channel.ChannelId);
        Assert.Equal("@apihandle", channel.Handle);
        Assert.Equal("avatars/remote-test.png", channel.ThumbnailPath);

        var visible = Assert.Single(context.ViewModel.VisibleChannels);
        Assert.Equal("API Name", visible.DisplayName);
        Assert.Equal("@apihandle", visible.Handle);

        // Avatar decoding stays lazy; it happens when the refreshed item is actually displayed.
        _ = visible.Avatar;
        Assert.Contains("avatars/remote-test.png", context.Avatars.RequestedPaths);

        Assert.True(context.ViewModel.HasNotification);
        Assert.True(context.ViewModel.IsNotificationSuccess);
        Assert.False(context.ViewModel.IsNotificationWarning);
        Assert.False(context.ViewModel.IsNotificationError);
        Assert.Equal("Channel metadata refreshed.", context.ViewModel.NotificationMessage);
        Assert.Equal(1, context.Youtube.ResolveCount);
        Assert.Single(context.Confirmations);
        Assert.Single(context.Store.Saved);

        var expiry = context.ViewModel.PendingNotificationExpiry;
        Assert.NotNull(expiry);
        Assert.Equal(TimeSpan.FromSeconds(4), context.Scheduler.LastDelay!.Value);
        Assert.Equal(1, context.Scheduler.CallCount);

        context.Scheduler.Complete();
        await expiry!;

        Assert.False(context.ViewModel.HasNotification);
        Assert.Empty(context.ViewModel.NotificationMessage);
    }

    [Fact]
    public async Task A_visible_notification_is_retranslated_when_the_language_changes()
    {
        using var context = new Context(Metadata());
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Equal("Channel metadata refreshed.", context.ViewModel.NotificationMessage);

        context.Localization.SetLanguage("fr");

        Assert.Equal("Métadonnées de la chaîne actualisées.", context.ViewModel.NotificationMessage);
    }

    [Fact]
    public void Long_preview_values_are_shortened_with_an_ellipsis()
    {
        var longText = new string('a', 240);
        var preview = new ChannelRefreshPreview(
            Guid.NewGuid(),
            "Deep Field",
            new ChannelMetadata(),
            new[]
            {
                new ChannelRefreshFieldChange(ChannelRefreshField.Description, longText, "Short"),
            });

        var viewModel = new ChannelRefreshViewModel(TestData.CreateLocalization(), preview);

        Assert.Equal(ChannelRefreshViewModel.MaxValueLength, viewModel.Changes[0].CurrentValue.Length);
        Assert.EndsWith("…", viewModel.Changes[0].CurrentValue);
        Assert.Equal("Short", viewModel.Changes[0].NewValue);
    }

    [Fact]
    public async Task Refresh_without_overwrites_skips_the_confirmation_and_applies_directly()
    {
        var channel = TestData.CreateChannel(
            "API Name",
            handle: "@apihandle",
            description: "API description");
        channel.ChannelId = RealChannelId;
        channel.Url = "https://www.youtube.com/@apihandle";
        using var context = new Context(Metadata(), channel: channel);
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Empty(context.Confirmations);
        Assert.Equal(1, context.Youtube.ResolveCount);
        Assert.Equal("API Name", channel.Name);
        Assert.Equal("@apihandle", channel.Handle);
        Assert.Equal(RealChannelId, channel.ChannelId);
        Assert.Equal("avatars/remote-test.png", channel.ThumbnailPath);
        Assert.Single(context.Store.Saved);
        Assert.True(context.ViewModel.IsNotificationSuccess);
    }

    [Fact]
    public async Task Refresh_that_only_fills_empty_fields_skips_the_confirmation()
    {
        var channel = TestData.CreateChannel("API Name", handle: null);
        channel.Handle = null;
        channel.Description = null;
        channel.ChannelId = null;
        using var context = new Context(Metadata(), channel: channel);
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Empty(context.Confirmations);
        Assert.Equal(1, context.Youtube.ResolveCount);
        Assert.Equal("@apihandle", channel.Handle);
        Assert.Equal("API description", channel.Description);
        Assert.Equal(RealChannelId, channel.ChannelId);
        Assert.True(context.ViewModel.IsNotificationSuccess);
    }

    [Fact]
    public async Task Cancelling_the_confirmation_leaves_data_files_and_notifications_untouched()
    {
        using var context = new Context(Metadata());
        var channel = Assert.Single(context.Library);
        context.ConfirmResult = false;
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Single(context.Confirmations);
        Assert.Equal(1, context.Youtube.ResolveCount);
        Assert.Equal("Old Name", channel.Name);
        Assert.Null(channel.Metadata);
        Assert.Null(channel.ThumbnailPath);
        Assert.Null(channel.ChannelId);
        Assert.Empty(context.Store.Saved);
        Assert.Equal(0, context.DownloadCount);
        Assert.False(context.ViewModel.HasNotification);
        Assert.Null(context.ViewModel.PendingNotificationExpiry);
    }

    [Fact]
    public async Task Refresh_without_a_confirmation_handler_cancels_instead_of_overwriting()
    {
        using var context = new Context(Metadata());
        var channel = Assert.Single(context.Library);
        context.ViewModel.ConfirmRefreshOverwrite = null;
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.Equal(1, context.Youtube.ResolveCount);
        Assert.Equal("Old Name", channel.Name);
        Assert.Null(channel.Metadata);
        Assert.Empty(context.Store.Saved);
        Assert.Equal(0, context.DownloadCount);
        Assert.False(context.ViewModel.HasNotification);
    }

    [Fact]
    public async Task Refresh_warns_when_only_part_of_the_metadata_is_available()
    {
        var metadata = new ChannelMetadata
        {
            Name = "API Name",
            RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
        };
        using var context = new Context(metadata);
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.True(context.ViewModel.HasNotification);
        Assert.True(context.ViewModel.IsNotificationWarning);
        Assert.False(context.ViewModel.IsNotificationSuccess);
        Assert.False(context.ViewModel.IsNotificationError);
        Assert.Equal(
            "Channel metadata was partially refreshed. Some details could not be retrieved.",
            context.ViewModel.NotificationMessage);

        // A warning stays visible until the user dismisses it.
        Assert.Null(context.ViewModel.PendingNotificationExpiry);
        Assert.Equal(0, context.Scheduler.CallCount);
        Assert.Equal("API Name", Assert.Single(context.Library).Name);
    }

    [Fact]
    public async Task Refresh_failure_shows_an_error_instead_of_a_success()
    {
        using var context = new Context(
            Metadata(),
            resolve: _ => throw new YouTubeApiException(YouTubeApiFailure.QuotaExceeded, "quota"));
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);

        Assert.True(context.ViewModel.HasNotification);
        Assert.True(context.ViewModel.IsNotificationError);
        Assert.False(context.ViewModel.IsNotificationSuccess);
        Assert.False(context.ViewModel.IsNotificationWarning);
        Assert.Equal(
            "The YouTube API quota is exhausted. Try again after midnight Pacific Time.",
            context.ViewModel.NotificationMessage);
        Assert.Null(context.ViewModel.PendingNotificationExpiry);
        Assert.Equal(1, context.Youtube.ResolveCount);
    }

    [Fact]
    public async Task Dismissing_a_success_notification_cancels_its_timer()
    {
        using var context = new Context(Metadata());
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshMetadataAsync(context.ViewModel.SelectedChannel!);
        var expiry = context.ViewModel.PendingNotificationExpiry;
        Assert.NotNull(expiry);

        context.ViewModel.DismissNotificationCommand.Execute(null);

        Assert.False(context.ViewModel.HasNotification);
        Assert.Null(context.ViewModel.PendingNotificationExpiry);

        // Completing the abandoned delay must not resurrect the banner.
        context.Scheduler.Complete();
        await expiry!;
        Assert.False(context.ViewModel.HasNotification);
    }
}
