using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// The shared grid/list selection set and the group operations built on it. Selection is
/// transient, ordered by the visible view, and always pruned when a filter hides an item.
/// </summary>
public class ChannelSelectionTests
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

    private static Channel[] CreateChannels(int count, Func<int, Channel>? factory = null)
    {
        var channels = new Channel[count];
        for (var index = 0; index < count; index++)
        {
            channels[index] = factory?.Invoke(index) ?? TestData.CreateChannel(
                "Channel" + (char)('A' + index),
                sortOrder: index);
        }

        return channels;
    }

    private static string[] VisibleNames(MainWindowViewModel viewModel) =>
        viewModel.VisibleChannels.Select(channel => channel.DisplayName).ToArray();

    private static ChannelViewModel Item(MainWindowViewModel viewModel, string name) =>
        viewModel.VisibleChannels.Single(channel => channel.DisplayName == name);

    [Fact]
    public void A_plain_selection_replaces_the_previous_one()
    {
        using var sample = new Sample(CreateChannels(3));
        var viewModel = sample.ViewModel;

        viewModel.SelectOnly(Item(viewModel, "ChannelA"));
        viewModel.SelectOnly(Item(viewModel, "ChannelC"));

        Assert.Equal(1, viewModel.SelectedCount);
        Assert.False(viewModel.HasMultipleSelection);
        Assert.True(viewModel.IsSelected(Item(viewModel, "ChannelC").Channel.Id));
        Assert.False(viewModel.IsSelected(Item(viewModel, "ChannelA").Channel.Id));
        Assert.Same(Item(viewModel, "ChannelC"), viewModel.SelectedChannel);
    }

    [Fact]
    public void Control_click_toggles_an_item_and_shift_click_selects_the_visible_range()
    {
        using var sample = new Sample(CreateChannels(6));
        var viewModel = sample.ViewModel;

        viewModel.SelectOnly(Item(viewModel, "ChannelB"));
        viewModel.ToggleSelection(Item(viewModel, "ChannelD"));
        viewModel.ToggleSelection(Item(viewModel, "ChannelA"));

        Assert.Equal(3, viewModel.SelectedCount);
        Assert.True(viewModel.HasMultipleSelection);
        Assert.Equal(
            new[] { "ChannelA", "ChannelB", "ChannelD" },
            viewModel.SelectedChannels.Select(channel => channel.DisplayName));

        viewModel.ToggleSelection(Item(viewModel, "ChannelA"));
        Assert.Equal(2, viewModel.SelectedCount);

        viewModel.SelectOnly(Item(viewModel, "ChannelB"));
        viewModel.ExtendSelectionTo(Item(viewModel, "ChannelE"));
        Assert.Equal(
            new[] { "ChannelB", "ChannelC", "ChannelD", "ChannelE" },
            viewModel.SelectedChannels.Select(channel => channel.DisplayName));
    }

    [Fact]
    public void Select_all_and_clear_cover_every_visible_item()
    {
        using var sample = new Sample(CreateChannels(4));
        var viewModel = sample.ViewModel;

        viewModel.SelectAllVisible();

        Assert.Equal(4, viewModel.SelectedCount);
        Assert.All(viewModel.VisibleChannels, channel => Assert.True(channel.IsSelected));

        viewModel.ClearSelection();

        Assert.Equal(0, viewModel.SelectedCount);
        Assert.Null(viewModel.SelectedChannel);
        Assert.All(viewModel.VisibleChannels, channel => Assert.False(channel.IsSelected));
    }

    [Fact]
    public void Filtering_prunes_hidden_items_and_keeps_the_visible_selection()
    {
        using var sample = new Sample(
            TestData.CreateChannel("Alpha", favorite: true, sortOrder: 0),
            TestData.CreateChannel("Bravo", sortOrder: 1),
            TestData.CreateChannel("Charlie", favorite: true, sortOrder: 2));
        var viewModel = sample.ViewModel;

        viewModel.SelectAllVisible();
        Assert.Equal(3, viewModel.SelectedCount);

        viewModel.PrimaryNavigation[1].SelectCommand.Execute(null);

        Assert.Equal(new[] { "Alpha", "Charlie" }, VisibleNames(viewModel));
        Assert.Equal(2, viewModel.SelectedCount);
        Assert.False(viewModel.IsSelected(sample.Library.Single(channel => channel.DisplayName == "Bravo").Id));
    }

    [Fact]
    public void Starting_a_drag_on_a_selected_item_drags_the_whole_selection()
    {
        using var sample = new Sample(CreateChannels(4));
        var viewModel = sample.ViewModel;
        var b = Item(viewModel, "ChannelB");
        var c = Item(viewModel, "ChannelC");

        viewModel.SelectOnly(b);
        viewModel.ToggleSelection(c);
        viewModel.ToggleSelection(Item(viewModel, "ChannelD"));

        var dragged = viewModel.BeginChannelDrag(c);

        Assert.Equal(
            new[] { "ChannelB", "ChannelC", "ChannelD" },
            dragged.Select(id => viewModel.VisibleChannels.Single(channel => channel.Channel.Id == id).DisplayName));
    }

    [Fact]
    public void Starting_a_drag_on_an_unselected_item_makes_it_the_only_selection()
    {
        using var sample = new Sample(CreateChannels(4));
        var viewModel = sample.ViewModel;
        var c = Item(viewModel, "ChannelC");

        viewModel.SelectOnly(Item(viewModel, "ChannelA"));
        viewModel.ToggleSelection(Item(viewModel, "ChannelB"));

        var dragged = viewModel.BeginChannelDrag(c);

        Assert.Equal(new[] { c.DisplayName }, dragged.Select(id =>
            viewModel.VisibleChannels.Single(channel => channel.Channel.Id == id).DisplayName));
        Assert.Equal(1, viewModel.SelectedCount);
        Assert.True(viewModel.IsSelected(c.Channel.Id));
    }

    [Fact]
    public void A_group_preview_removes_the_group_and_shows_one_ghost_with_a_count()
    {
        using var sample = new Sample(CreateChannels(6));
        var viewModel = sample.ViewModel;
        var b = Item(viewModel, "ChannelB");
        var d = Item(viewModel, "ChannelD");

        viewModel.SelectOnly(b);
        viewModel.ToggleSelection(d);

        Assert.True(viewModel.ShowChannelDropPreview(
            new[] { b.Channel.Id, d.Channel.Id },
            slot: 3));

        Assert.Equal(3, viewModel.DropPreviewIndex);
        Assert.Equal(5, viewModel.DropPreviewOrderCount);
        Assert.Equal(2, viewModel.DropPlaceholder!.DropCount);
        Assert.Equal(
            new[] { "ChannelA", "ChannelB", "ChannelC", "ChannelD", "ChannelE", "ChannelF" },
            VisibleNames(viewModel));

        var names = viewModel.ListRows
            .SelectMany(row => row.Channels)
            .Select(channel => channel.IsDropPlaceholder ? "*" : channel.DisplayName)
            .ToArray();
        Assert.Equal(
            new[] { "ChannelA", "ChannelC", "ChannelE", "*", "ChannelF" },
            names);
    }

    [Fact]
    public async Task A_group_drop_lands_consecutively_at_the_previewed_slot_in_one_save()
    {
        using var sample = new Sample(CreateChannels(6));
        var viewModel = sample.ViewModel;
        var b = Item(viewModel, "ChannelB");
        var d = Item(viewModel, "ChannelD");
        var moved = new[] { b.Channel.Id, d.Channel.Id };

        Assert.True(viewModel.ShowChannelDropPreview(moved, slot: 4));
        Assert.True(viewModel.CompleteChannelDropPreview());

        Assert.Equal(
            new[] { "ChannelA", "ChannelC", "ChannelE", "ChannelF", "ChannelB", "ChannelD" },
            VisibleNames(viewModel));
        Assert.Equal(
            VisibleNames(viewModel),
            ChannelOrdering.SortPersonalized(sample.Library).Select(channel => channel.DisplayName));

        await sample.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, sample.Store.SaveCount);
    }

    [Fact]
    public void A_group_move_in_a_filtered_view_keeps_hidden_channels_in_order()
    {
        using var sample = new Sample(
            TestData.CreateChannel("Alpha", favorite: true, sortOrder: 0),
            TestData.CreateChannel("Bravo", sortOrder: 1),
            TestData.CreateChannel("Charlie", favorite: true, sortOrder: 2),
            TestData.CreateChannel("Delta", sortOrder: 3),
            TestData.CreateChannel("Echo", favorite: true, sortOrder: 4));
        var viewModel = sample.ViewModel;
        var hiddenNames = new[] { "Bravo", "Delta" };

        viewModel.PrimaryNavigation[1].SelectCommand.Execute(null);
        Assert.Equal(new[] { "Alpha", "Charlie", "Echo" }, VisibleNames(viewModel));

        var alpha = Item(viewModel, "Alpha");
        var echo = Item(viewModel, "Echo");
        Assert.True(viewModel.ShowChannelDropPreview(new[] { alpha.Channel.Id, echo.Channel.Id }, slot: 1));
        Assert.True(viewModel.CompleteChannelDropPreview());

        Assert.Equal(new[] { "Charlie", "Alpha", "Echo" }, VisibleNames(viewModel));
        Assert.Equal(
            hiddenNames,
            ChannelOrdering.SortPersonalized(sample.Library)
                .Where(channel => !channel.IsFavorite)
                .Select(channel => channel.DisplayName));
    }

    [Fact]
    public async Task Moving_selected_channels_to_a_category_uses_one_save()
    {
        using var sample = new Sample(CreateChannels(4));
        var viewModel = sample.ViewModel;
        var a = Item(viewModel, "ChannelA");
        var c = Item(viewModel, "ChannelC");

        Assert.True(viewModel.MoveChannelsToCategory(
            new[] { a.Channel.Id, c.Channel.Id },
            BuiltInCategories.ScienceId));

        Assert.Equal(BuiltInCategories.ScienceId, sample.Manager.FindChannel(a.Channel.Id)!.CategoryId);
        Assert.Equal(BuiltInCategories.ScienceId, sample.Manager.FindChannel(c.Channel.Id)!.CategoryId);
        await sample.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, sample.Store.SaveCount);
    }

    [Fact]
    public async Task A_bulk_delete_confirmation_states_the_count_and_deletes_in_one_save()
    {
        using var sample = new Sample(CreateChannels(4));
        var viewModel = sample.ViewModel;
        var channels = new[] { Item(viewModel, "ChannelA"), Item(viewModel, "ChannelB") }
            .Select(item => item.Channel)
            .ToArray();

        var delete = ChannelDeleteViewModel.ForChannels(
            sample.Localization,
            channels,
            () => sample.Manager.DeleteManyAsync(channels.Select(channel => channel.Id).ToArray()));

        Assert.Contains("2", delete.Title);
        Assert.Contains("2", delete.Url);

        await delete.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(2, sample.Library.Count);
        Assert.Equal(
            new[] { "ChannelC", "ChannelD" },
            VisibleNames(viewModel));
        await sample.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, sample.Store.SaveCount);
    }

    [Fact]
    public async Task The_final_group_order_survives_a_reload()
    {
        using var sample = new Sample(CreateChannels(5));
        var viewModel = sample.ViewModel;
        var b = Item(viewModel, "ChannelB");
        var d = Item(viewModel, "ChannelD");
        var moved = new[] { b.Channel.Id, d.Channel.Id };

        Assert.True(viewModel.ShowChannelDropPreview(moved, slot: 3));
        Assert.True(viewModel.CompleteChannelDropPreview());
        await sample.Manager.FlushAsync(TestContext.Current.CancellationToken);

        var expected = VisibleNames(viewModel);
        sample.Store.LoadResult = sample.Store.Saved.Last();

        var restoredLibrary = new ChannelLibrary();
        restoredLibrary.Replace(sample.Store.LoadResult!);
        using var persistence = new ChannelLibraryPersistence(restoredLibrary, new FakeChannelStore());
        persistence.Activate();
        var avatars = new AvatarCache(sample.Temp.Path);
        var manager = new ChannelManager(restoredLibrary, TestData.CreateCatalog(), persistence, avatars);
        using var restored = TestData.CreateViewModel(
            restoredLibrary,
            localization: sample.Localization,
            channelManager: manager);

        Assert.Equal(
            expected,
            restored.VisibleChannels.Select(channel => channel.DisplayName));
    }
}
