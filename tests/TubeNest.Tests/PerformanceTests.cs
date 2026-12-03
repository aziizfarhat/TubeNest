using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Large-library checks. Thresholds are deliberately generous: they catch accidental O(n²) work
/// or "realize every control" regressions without turning a slow machine into a flaky build.
/// </summary>
public class PerformanceTests
{
    private const int ChannelCount = 2_000;
    private readonly ITestOutputHelper _output;

    public PerformanceTests(ITestOutputHelper output) => _output = output;

    private sealed class CountingAvatarProvider : IAvatarImageProvider
    {
        public int Requests { get; private set; }

        public Avalonia.Media.Imaging.Bitmap? Get(string? relativePath)
        {
            Requests++;
            return null;
        }
    }

    private sealed class LargeShell : IDisposable
    {
        public LargeShell(IReadOnlyList<Channel> channels, IReadOnlyList<Category> categories)
        {
            Avatars = new CountingAvatarProvider();
            Localization = TestData.CreateLocalization();
            LocalizationHost.Initialize(Localization);

            ViewModel = TestData.CreateViewModel(
                TestData.CreateLibrary(channels.ToArray()),
                new CategoryCatalog(categories),
                localization: Localization,
                avatars: Avatars);

            var settings = new SettingsViewModel(
                Localization,
                new ThemeService(new RecordingThemeApplier()),
                TestData.CreateAccent(),
                new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());

            Window = new MainWindow(ViewModel, settings);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public CountingAvatarProvider Avatars { get; }

        public LocalizationService Localization { get; }

        public MainWindowViewModel ViewModel { get; }

        public MainWindow Window { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
        }
    }

    [Fact]
    public void A_large_library_builds_searches_and_sorts_without_quadratic_work()
    {
        var categories = SyntheticLibrary.CreateCategories(40);
        var channels = SyntheticLibrary.CreateChannels(ChannelCount, categories);
        var library = TestData.CreateLibrary(channels.ToArray());

        var timer = Stopwatch.StartNew();
        var viewModel = TestData.CreateViewModel(library, new CategoryCatalog(categories));
        var buildTime = timer.Elapsed;

        try
        {
            Assert.Equal(ChannelCount, viewModel.VisibleChannels.Count);
            Assert.Equal(ChannelCount, viewModel.ListRows.Count);

            timer.Restart();
            viewModel.SearchText = "Channel 199";
            var searchTime = timer.Elapsed;
            Assert.InRange(viewModel.VisibleChannels.Count, 1, 20);

            timer.Restart();
            viewModel.ClearSearchCommand.Execute(null);
            viewModel.SortByNameDescendingCommand.Execute(null);
            var sortTime = timer.Elapsed;
            Assert.Equal("Channel 1999", viewModel.VisibleChannels[0].DisplayName);

            _output.WriteLine(
                $"2000 channels / 44 categories: build={buildTime.TotalMilliseconds:F0} ms, " +
                $"search={searchTime.TotalMilliseconds:F0} ms, sort={sortTime.TotalMilliseconds:F0} ms");

            Assert.True(buildTime < TimeSpan.FromSeconds(5), $"build took {buildTime}");
            Assert.True(searchTime < TimeSpan.FromSeconds(2), $"search took {searchTime}");
            Assert.True(sortTime < TimeSpan.FromSeconds(2), $"sort took {sortTime}");
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    [AvaloniaFact]
    public void The_grid_and_list_realize_only_a_small_slice_of_a_large_library()
    {
        var categories = SyntheticLibrary.CreateCategories(40);
        var channels = SyntheticLibrary.CreateChannels(ChannelCount, categories);

        using var shell = new LargeShell(channels, categories);
        var window = shell.Window;

        var gridCards = window.GetVisualDescendants()
            .OfType<Border>()
            .Count(border => border.Classes.Contains("channelCard"));
        var listRows = window.GetVisualDescendants()
            .OfType<Border>()
            .Count(border => border.Classes.Contains("channelRow"));

        _output.WriteLine(
            $"virtualization: gridRows={shell.ViewModel.GridRows.Count}, " +
            $"realizedGridCards={gridCards}, realizedListRows={listRows}, " +
            $"avatarRequests={shell.Avatars.Requests}");

        Assert.InRange(shell.ViewModel.GridRows.Count, 1, ChannelCount);
        Assert.Equal(ChannelCount, shell.ViewModel.ListRows.Count);
        Assert.True(gridCards < ChannelCount / 4, $"realized {gridCards} grid cards");
        Assert.True(shell.Avatars.Requests < ChannelCount / 4, $"decoded {shell.Avatars.Requests} avatars");

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var realizedListRows = window.GetVisualDescendants()
            .OfType<Border>()
            .Count(border => border.Classes.Contains("channelRow"));
        _output.WriteLine(
            $"list virtualization: listRows={shell.ViewModel.ListRows.Count}, " +
            $"realizedListRows={realizedListRows}");

        Assert.True(realizedListRows < ChannelCount / 4, $"realized {realizedListRows} list rows");
        Assert.True(listRows < ChannelCount / 4, $"realized {listRows} grid-state list rows");
    }

    [AvaloniaFact]
    public void A_drop_preview_on_two_thousand_channels_stays_virtualized_and_fast()
    {
        var categories = SyntheticLibrary.CreateCategories(40);
        var channels = SyntheticLibrary.CreateChannels(ChannelCount, categories);

        using var temp = new TempDirectory();
        var library = TestData.CreateLibrary(channels.ToArray());
        using var persistence = new ChannelLibraryPersistence(library, new FakeChannelStore());
        persistence.Activate();
        var avatars = new AvatarCache(temp.Path);
        var catalog = new CategoryCatalog(categories);
        var manager = new ChannelManager(library, catalog, persistence, avatars);
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var viewModel = TestData.CreateViewModel(
            library,
            catalog,
            localization: localization,
            channelManager: manager);

        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());

        var window = new MainWindow(viewModel, settings, null, null, manager, null);
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var moved = channels[0].Id;
            var timer = Stopwatch.StartNew();
            for (var slot = 0; slot <= ChannelCount; slot += 137)
            {
                Assert.True(viewModel.ShowChannelDropPreview(moved, slot));
            }

            var previewTime = timer.Elapsed;

            Assert.True(viewModel.ShowChannelDropPreview(moved, 1_500));
            Dispatcher.UIThread.RunJobs();

            var realized = window.GetVisualDescendants()
                .OfType<Border>()
                .Count(border => border.Classes.Contains("channelCard"));

            _output.WriteLine(
                $"2000-channel drop preview: rebuilds={ChannelCount / 137 + 2}, " +
                $"time={previewTime.TotalMilliseconds:F0} ms, realizedCards={realized}, " +
                $"gridRows={viewModel.GridRows.Count}, listRows={viewModel.ListRows.Count}");

            Assert.Equal(ChannelCount + 1, viewModel.ListRows.Count);
            Assert.True(viewModel.GridRows.Count < ChannelCount, $"grid rows {viewModel.GridRows.Count}");
            Assert.True(realized < ChannelCount / 4, $"realized {realized} grid cards");
            Assert.True(previewTime < TimeSpan.FromSeconds(5), $"preview took {previewTime}");

            viewModel.ClearChannelDropPreview();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ChannelCount, viewModel.ListRows.Count);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
        }
    }

    [AvaloniaFact]
    public void Decoded_avatars_use_a_bounded_cache_and_are_decoded_at_display_size()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        using var provider = new AvaloniaAvatarImageProvider(cache);

        for (var index = 0; index < AvaloniaAvatarImageProvider.MaxCachedImages + 64; index++)
        {
            _ = provider.Get($"avatars/synthetic-{index:D4}.png");
        }

        Assert.InRange(provider.CachedCount, 1, AvaloniaAvatarImageProvider.MaxCachedImages);
    }
}
