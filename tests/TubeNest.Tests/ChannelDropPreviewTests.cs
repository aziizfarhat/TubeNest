using Avalonia;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// The presentation-only drop preview. Showing a preview must never touch the persisted rank: it
/// removes the dragged channel from the projected layout, inserts one ghost at the same slot
/// <c>k</c> the drop will use, and completing the drop lands the channel exactly there.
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

    private static Channel[] CreateChannels(int count = 5) =>
        Enumerable.Range(0, count)
            .Select(index => TestData.CreateChannel(
                "Channel" + (char)('A' + index),
                sortOrder: index))
            .ToArray();

    private static string[] Names(IEnumerable<ChannelViewModel> channels) =>
        channels.Select(channel => channel.DisplayName).ToArray();

    private static string[] VisibleNames(MainWindowViewModel viewModel) =>
        Names(viewModel.VisibleChannels);

    private static string[] ListNames(MainWindowViewModel viewModel) =>
        viewModel.ListRows
            .SelectMany(row => row.Channels)
            .Select(channel => channel.IsDropPlaceholder ? "*" : channel.DisplayName)
            .ToArray();

    private static ChannelViewModel Placeholder(MainWindowViewModel viewModel) =>
        Assert.Single(
            viewModel.ListRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);

    private static string[] Expected(int count, int from, int slot)
    {
        var names = Enumerable.Range(0, count)
            .Select(index => "Channel" + (char)('A' + index))
            .ToList();
        var moved = names[from];
        names.RemoveAt(from);
        names.Insert(slot, moved);
        return names.ToArray();
    }

    [Fact]
    public void A_preview_removes_the_dragged_card_and_inserts_one_ghost_at_the_slot()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var ranks = sample.Library.ToDictionary(channel => channel.Id, channel => channel.SortOrder);

        Assert.True(viewModel.ShowChannelDropPreview(ids["ChannelA"], 3));

        Assert.Equal(3, viewModel.DropPreviewIndex);
        Assert.Equal(
            new[] { "ChannelA", "ChannelB", "ChannelC", "ChannelD", "ChannelE" },
            VisibleNames(viewModel));
        Assert.All(sample.Library, channel => Assert.Equal(ranks[channel.Id], channel.SortOrder));

        var placeholder = Placeholder(viewModel);
        Assert.True(placeholder.IsDropPlaceholder);
        Assert.False(placeholder.CanReorder);
        Assert.DoesNotContain(placeholder, viewModel.VisibleChannels);

        // Rest is B, C, D, E; the ghost marks the gap before E (index 3).
        Assert.Equal(
            new[] { "ChannelB", "ChannelC", "ChannelD", "*", "ChannelE" },
            ListNames(viewModel));
        Assert.Equal(5, viewModel.ListRows.Count);
    }

    [Fact]
    public void Moving_the_preview_reuses_a_single_ghost_and_clear_restores_the_rows()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var listRows = viewModel.ListRows.Count;

        Assert.True(viewModel.ShowChannelDropPreview(ids["ChannelA"], 1));
        Assert.Equal(1, viewModel.DropPreviewIndex);
        var first = Placeholder(viewModel);

        Assert.True(viewModel.ShowChannelDropPreview(ids["ChannelA"], 4));
        Assert.Equal(4, viewModel.DropPreviewIndex);
        var moved = Placeholder(viewModel);

        Assert.Same(first, moved);
        Assert.Equal(
            new[] { "ChannelB", "ChannelC", "ChannelD", "ChannelE", "*" },
            ListNames(viewModel));

        viewModel.ClearChannelDropPreview();

        Assert.Equal(-1, viewModel.DropPreviewIndex);
        Assert.DoesNotContain(
            viewModel.ListRows.SelectMany(row => row.Channels),
            channel => channel.IsDropPlaceholder);
        Assert.Equal(listRows, viewModel.ListRows.Count);
        Assert.Equal(
            new[] { "ChannelA", "ChannelB", "ChannelC", "ChannelD", "ChannelE" },
            VisibleNames(viewModel));
    }

    [Fact]
    public void Completing_a_preview_persists_exactly_the_previewed_slot()
    {
        for (var from = 0; from < 5; from++)
        {
            for (var slot = 0; slot < 5; slot++)
            {
                using var sample = new Sample(CreateChannels());
                var viewModel = sample.ViewModel;
                var channel = viewModel.VisibleChannels[from];

                Assert.True(viewModel.ShowChannelDropPreview(channel.Channel.Id, slot));
                var previewGhost = Placeholder(viewModel);
                Assert.Equal(slot, viewModel.DropPreviewIndex);
                Assert.Equal(
                    Expected(5, from, slot),
                    ListNames(viewModel).Select(name => name == "*" ? channel.DisplayName : name));

                Assert.True(viewModel.CompleteChannelDropPreview());

                Assert.False(previewGhost.IsDropPlaceholder);
                Assert.Equal(-1, viewModel.DropPreviewIndex);
                Assert.Equal(Expected(5, from, slot), VisibleNames(viewModel));
                Assert.Equal(
                    Expected(5, from, slot),
                    ChannelOrdering.SortPersonalized(sample.Library)
                        .Select(item => item.DisplayName));
            }
        }
    }

    [Theory]
    [InlineData(1, 5, false)]
    [InlineData(7, 5, false)]
    [InlineData(1, 5, true)]
    [InlineData(7, 2, true)]
    public void The_owner_examples_land_on_the_previewed_ghost(int from, int slot, bool listView)
    {
        using var sample = new Sample(CreateChannels(9));
        var viewModel = sample.ViewModel;
        viewModel.GridColumns = 3;

        if (listView)
        {
            viewModel.SetListViewCommand.Execute(null);
        }

        var channel = viewModel.VisibleChannels[from];
        Assert.True(viewModel.ShowChannelDropPreview(channel.Channel.Id, slot));
        Assert.Equal(slot, viewModel.DropPreviewIndex);

        var ghostIndex = viewModel.ListRows
            .SelectMany(row => row.Channels)
            .ToList()
            .FindIndex(item => item.IsDropPlaceholder);
        Assert.Equal(slot, ghostIndex);

        Assert.True(viewModel.CompleteChannelDropPreview());
        Assert.Equal(
            slot,
            viewModel.VisibleChannels
                .ToList()
                .FindIndex(item => item.Channel.Id == channel.Channel.Id));
        Assert.Equal(Expected(9, from, slot), VisibleNames(viewModel));
    }

    [Fact]
    public void Every_source_slot_and_grid_column_count_lands_on_the_previewed_slot()
    {
        foreach (var count in new[] { 2, 3, 5, 9 })
        {
            foreach (var columns in new[] { 1, 2, 3, 4 })
            {
                for (var from = 0; from < count; from++)
                {
                    for (var slot = 0; slot < count; slot++)
                    {
                        using var sample = new Sample(CreateChannels(count));
                        var viewModel = sample.ViewModel;
                        viewModel.GridColumns = columns;
                        var channel = viewModel.VisibleChannels[from];

                        Assert.True(viewModel.ShowChannelDropPreview(channel.Channel.Id, slot));

                        var cells = viewModel.ListRows
                            .SelectMany(row => row.Channels)
                            .ToList();
                        Assert.Equal(slot, cells.FindIndex(item => item.IsDropPlaceholder));

                        Assert.True(viewModel.CompleteChannelDropPreview());
                        Assert.Equal(
                            slot,
                            viewModel.VisibleChannels
                                .ToList()
                                .FindIndex(item => item.Channel.Id == channel.Channel.Id));
                    }
                }
            }
        }
    }

    [Fact]
    public void A_preview_is_refused_outside_the_personalized_sort()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        viewModel.SortByNameAscendingCommand.Execute(null);

        Assert.False(viewModel.CanReorderChannels);
        Assert.False(viewModel.ShowChannelDropPreview(ids["ChannelA"], 3));
        Assert.Equal(-1, viewModel.DropPreviewIndex);
        Assert.DoesNotContain(
            viewModel.ListRows.SelectMany(row => row.Channels),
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

        Assert.False(viewModel.ShowChannelDropPreview(sampleChannel.Id, 0));

        // The only neighbouring anchor is the sample, so the real channel has nowhere legal to
        // land even though its own slot is valid.
        Assert.False(viewModel.ShowChannelDropPreview(real.Id, 0));
        Assert.False(viewModel.CompleteChannelDropPreview());
    }

    [Fact]
    public void Every_pointer_lands_on_the_previewed_ghost_in_the_layout_coordinate_space()
    {
        const double cardWidth = 234;
        const double cardHeight = 152;
        const double gap = 16;

        // Avalonia keeps translated bounds and drag positions in layout coordinates where X
        // increases, even when a right-to-left visual is mirrored while rendering. These bounds
        // are therefore the same in both directions; RtlDragDropTests drives the real RTL controls.
        foreach (var columns in new[] { 1, 2, 3 })
        {
            foreach (var count in new[] { 3, 5 })
            {
                var bounds = new Rect[count];
                for (var index = 0; index < count; index++)
                {
                    var row = index / columns;
                    var column = index % columns;
                    bounds[index] = new Rect(
                        column * (cardWidth + gap),
                        row * (cardHeight + gap),
                        cardWidth,
                        cardHeight);
                }

                for (var from = 0; from < count; from++)
                {
                    foreach (var cell in bounds)
                    {
                        var centre = cell.Center;
                        foreach (var x in new[]
                                 {
                                     centre.X,
                                     centre.X - (cardWidth * 0.45),
                                     centre.X + (cardWidth * 0.45),
                                 })
                        {
                            using var sample = new Sample(CreateChannels(count));
                            var viewModel = sample.ViewModel;
                            viewModel.GridColumns = columns;
                            var channel = viewModel.VisibleChannels[from];

                            var slot = ChannelDropIndex.Compute(
                                bounds,
                                new Point(x, centre.Y),
                                columns);
                            var expected = Math.Clamp(slot, 0, count - 1);

                            Assert.True(viewModel.ShowChannelDropPreview(channel.Channel.Id, slot));
                            Assert.Equal(expected, viewModel.DropPreviewIndex);

                            var cells = viewModel.ListRows
                                .SelectMany(row => row.Channels)
                                .ToList();
                            Assert.Equal(expected, cells.FindIndex(item => item.IsDropPlaceholder));

                            Assert.True(viewModel.CompleteChannelDropPreview());
                            Assert.Equal(
                                expected,
                                viewModel.VisibleChannels
                                    .ToList()
                                    .FindIndex(item => item.Channel.Id == channel.Channel.Id));
                        }
                    }
                }
            }
        }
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
