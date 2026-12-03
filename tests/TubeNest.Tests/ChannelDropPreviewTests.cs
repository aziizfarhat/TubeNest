using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// The presentation-only drop preview. Showing a preview must never touch the persisted rank: it
/// projects one ghost placeholder into the virtualized rows, the placeholder moves as the pointer
/// moves, and completing the drop writes exactly the slot the ghost showed.
/// </summary>
public class ChannelDropPreviewTests
{
    private sealed class Sample : IDisposable
    {
        public Sample(params Channel[] channels)
        {
            Localization = TestData.CreateLocalization();
            Library = TestData.CreateLibrary(channels);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Manager = new ChannelManager(Library, TestData.CreateCatalog(), Persistence, Avatars);
            ViewModel = TestData.CreateViewModel(
                Library,
                localization: Localization,
                channelManager: Manager);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public LocalizationService Localization { get; }

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public MainWindowViewModel ViewModel { get; }

        public void Dispose()
        {
            ViewModel.Dispose();
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static Channel[] CreateChannels() => new[]
    {
        TestData.CreateChannel("Alpha", sortOrder: 0),
        TestData.CreateChannel("Bravo", sortOrder: 1),
        TestData.CreateChannel("Charlie", sortOrder: 2),
        TestData.CreateChannel("Delta", sortOrder: 3),
        TestData.CreateChannel("Echo", sortOrder: 4),
    };

    private static string[] Names(IEnumerable<ChannelViewModel> channels) =>
        channels.Select(channel => channel.DisplayName).ToArray();

    private static string[] VisibleNames(MainWindowViewModel viewModel) =>
        Names(viewModel.VisibleChannels);

    private static string[] GridNames(MainWindowViewModel viewModel) =>
        Names(viewModel.GridRows.SelectMany(row => row.Channels));

    private static string[] ListNames(MainWindowViewModel viewModel) =>
        Names(viewModel.ListRows.SelectMany(row => row.Channels));

    private static ChannelViewModel Placeholder(MainWindowViewModel viewModel) =>
        Assert.Single(
            viewModel.GridRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);

    [Fact]
    public void A_preview_inserts_one_ghost_at_the_slot_without_mutating_the_rank()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var ranks = sample.Library.ToDictionary(channel => channel.Id, channel => channel.SortOrder);

        Assert.True(viewModel.ShowChannelDropPreview(ids["Alpha"], 3));

        Assert.Equal(3, viewModel.DropPreviewIndex);
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" }, VisibleNames(viewModel));
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" },
            sample.Library.OrderBy(channel => channel.SortOrder).Select(channel => channel.DisplayName));
        Assert.All(
            sample.Library,
            channel => Assert.Equal(ranks[channel.Id], channel.SortOrder));

        var placeholder = Placeholder(viewModel);
        Assert.True(placeholder.IsDropPlaceholder);
        Assert.False(placeholder.CanReorder);
        Assert.DoesNotContain(placeholder, viewModel.VisibleChannels);

        // Default columns is four: the ghost lands at the end of the first row.
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Alpha", "Delta", "Echo" },
            GridNames(viewModel));
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Alpha", "Delta", "Echo" },
            ListNames(viewModel));
        Assert.Equal(2, viewModel.GridRows.Count);
        Assert.Equal(6, viewModel.ListRows.Count);
    }

    [Fact]
    public void Moving_the_preview_reuses_a_single_ghost_and_clear_restores_the_rows()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var ghostRows = viewModel.GridRows.Count;
        var listRows = viewModel.ListRows.Count;

        Assert.True(viewModel.ShowChannelDropPreview(ids["Alpha"], 1));
        Assert.Equal(1, viewModel.DropPreviewIndex);
        var first = Placeholder(viewModel);

        Assert.True(viewModel.ShowChannelDropPreview(ids["Alpha"], 4));
        Assert.Equal(4, viewModel.DropPreviewIndex);
        var moved = Placeholder(viewModel);

        Assert.Single(
            viewModel.GridRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);
        Assert.Same(first, moved);
        Assert.True(moved.IsDropPlaceholder);
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Delta", "Alpha", "Echo" },
            GridNames(viewModel));

        viewModel.ClearChannelDropPreview();

        Assert.Equal(-1, viewModel.DropPreviewIndex);
        Assert.DoesNotContain(
            viewModel.GridRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);
        Assert.DoesNotContain(
            viewModel.ListRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);
        Assert.Equal(ghostRows, viewModel.GridRows.Count);
        Assert.Equal(listRows, viewModel.ListRows.Count);
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" }, GridNames(viewModel));
    }

    [Theory]
    [InlineData(3, new[] { "Bravo", "Charlie", "Alpha", "Delta", "Echo" })]
    [InlineData(1, new[] { "Alpha", "Echo", "Bravo", "Charlie", "Delta" })]
    [InlineData(5, new[] { "Bravo", "Charlie", "Delta", "Echo", "Alpha" })]
    public void Completing_a_preview_persists_exactly_the_previewed_slot(
        int slot,
        string[] expected)
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var movedId = slot == 1 ? ids["Echo"] : ids["Alpha"];

        Assert.True(viewModel.ShowChannelDropPreview(movedId, slot));
        var previewGhost = Placeholder(viewModel);
        var previewSlot = viewModel.DropPreviewIndex;

        Assert.True(viewModel.CompleteChannelDropPreview());

        Assert.False(previewGhost.IsDropPlaceholder);
        Assert.Equal(-1, viewModel.DropPreviewIndex);
        Assert.Equal(expected, VisibleNames(viewModel));
        Assert.Equal(
            expected,
            ChannelOrdering.SortPersonalized(sample.Library)
                .Select(channel => channel.DisplayName));

        // The persisted order agrees with the ghost's on-screen gap.
        Assert.Equal(previewSlot, slot);
    }

    [Fact]
    public void A_preview_is_refused_outside_the_personalized_sort()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        viewModel.SortByNameAscendingCommand.Execute(null);

        Assert.False(viewModel.CanReorderChannels);
        Assert.False(viewModel.ShowChannelDropPreview(ids["Alpha"], 3));
        Assert.Equal(-1, viewModel.DropPreviewIndex);
        Assert.DoesNotContain(
            viewModel.GridRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);
        Assert.False(viewModel.CompleteChannelDropPreview());
    }

    [Fact]
    public void Sample_channels_cannot_be_previewed_or_completed()
    {
        var sampleChannel = TestData.CreateChannel("Sample", sortOrder: 0);
        sampleChannel.IsSample = true;
        var real = TestData.CreateChannel("Real", sortOrder: 1);
        using var sample = new Sample(sampleChannel, real);
        var viewModel = sample.ViewModel;

        Assert.False(viewModel.ShowChannelDropPreview(sampleChannel.Id, 1));

        // The only neighbouring anchor is the sample, so the real channel has nowhere legal to
        // land even though its own slot is valid.
        Assert.False(viewModel.ShowChannelDropPreview(real.Id, 0));
        Assert.False(viewModel.CompleteChannelDropPreview());
    }

    [Fact]
    public void Completing_without_a_preview_is_a_safe_no_op()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var expected = VisibleNames(viewModel);

        Assert.False(viewModel.CompleteChannelDropPreview());
        Assert.Equal(expected, VisibleNames(viewModel));
        Assert.Equal(-1, viewModel.DropPreviewIndex);
    }
}
