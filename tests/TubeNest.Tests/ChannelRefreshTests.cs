using Avalonia.Media.Imaging;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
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
            Func<string, ChannelMetadata>? resolve = null)
        {
            Temp = new TempDirectory();
            Library = TestData.CreateLibrary(TestData.CreateChannel("Old Name"));
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Youtube = new FakeYouTubeService(resolve ?? (_ => metadata));
            Manager = new ChannelManager(
                Library,
                TestData.CreateCatalog(),
                Persistence,
                new AvatarCache(Temp.Path),
                Youtube,
                downloader ?? new FakeAvatarDownloader());
            Scheduler = new FakeNotificationScheduler();
            Avatars = new RecordingAvatarProvider();
            ViewModel = TestData.CreateViewModel(
                Library,
                channelManager: Manager,
                avatars: Avatars,
                notificationScheduler: Scheduler);
        }

        public TempDirectory Temp { get; }

        public FakeChannelStore Store { get; } = new();

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public FakeYouTubeService Youtube { get; }

        public ChannelManager Manager { get; }

        public FakeNotificationScheduler Scheduler { get; }

        public RecordingAvatarProvider Avatars { get; }

        public MainWindowViewModel ViewModel { get; }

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

        await context.ViewModel.RefreshSelectedChannelCommand.ExecuteAsync(null);

        Assert.Equal("API Name", channel.Name);
        Assert.Equal("API description", channel.Description);
        Assert.Equal(RealChannelId, channel.ChannelId);
        Assert.Equal("@apihandle", channel.Handle);
        Assert.Equal("avatars/remote-test.png", channel.ThumbnailPath);

        var visible = Assert.Single(context.ViewModel.VisibleChannels);
        Assert.Equal("API Name", visible.DisplayName);
        Assert.Equal("@apihandle", visible.Handle);
        Assert.Contains("avatars/remote-test.png", context.Avatars.RequestedPaths);

        Assert.True(context.ViewModel.HasNotification);
        Assert.True(context.ViewModel.IsNotificationSuccess);
        Assert.False(context.ViewModel.IsNotificationWarning);
        Assert.False(context.ViewModel.IsNotificationError);
        Assert.Equal("Channel metadata refreshed.", context.ViewModel.NotificationMessage);
        Assert.Equal(1, context.Youtube.ResolveCount);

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
    public async Task Refresh_warns_when_only_part_of_the_metadata_is_available()
    {
        var metadata = new ChannelMetadata
        {
            Name = "API Name",
            RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
        };
        using var context = new Context(metadata);
        context.SelectOnlyChannel();

        await context.ViewModel.RefreshSelectedChannelCommand.ExecuteAsync(null);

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

        await context.ViewModel.RefreshSelectedChannelCommand.ExecuteAsync(null);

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

        await context.ViewModel.RefreshSelectedChannelCommand.ExecuteAsync(null);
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
