using Avalonia;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Helpers;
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
/// Reordering and sidebar category moves as the shell exposes them. The pure rank permutation is
/// covered by <see cref="ChannelRankingTests"/>; these tests prove the view model combines it with
/// the active filter, the sort gate, persistence and the sidebar counts.
/// </summary>
public class ChannelDragDropTests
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
            Settings = new RecordingSettingsService();
            ViewModel = TestData.CreateViewModel(
                Library,
                localization: Localization,
                settings: Settings,
                channelManager: Manager);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public LocalizationService Localization { get; }

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public RecordingSettingsService Settings { get; }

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
        TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, sortOrder: 0, description: "space"),
        TestData.CreateChannel("Bravo", BuiltInCategories.GamingId, sortOrder: 1, description: "music"),
        TestData.CreateChannel("Charlie", BuiltInCategories.ScienceId, sortOrder: 2, description: "space"),
        TestData.CreateChannel("Delta", BuiltInCategories.ScienceId, sortOrder: 3, description: "space"),
        TestData.CreateChannel("Echo", BuiltInCategories.GamingId, sortOrder: 4, description: "music"),
    };

    private static string[] GlobalNames(ChannelLibrary library) =>
        ChannelOrdering.SortPersonalized(library).Select(channel => channel.DisplayName).ToArray();

    private static string[] VisibleNames(MainWindowViewModel viewModel) =>
        viewModel.VisibleChannels.Select(channel => channel.DisplayName).ToArray();

    private static NavigationItemViewModel Category(MainWindowViewModel viewModel, string? categoryId) =>
        viewModel.Categories.Single(item => item.CategoryId == categoryId);

    private static void AssertRanks(ChannelLibrary library, IReadOnlyDictionary<Guid, int> ranks)
    {
        Assert.All(library, channel => Assert.Equal(ranks[channel.Id], channel.SortOrder));
    }

    [Fact]
    public void Reordering_inside_a_category_view_places_the_channel_between_its_visible_neighbours()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        Category(viewModel, BuiltInCategories.ScienceId).SelectCommand.Execute(null);
        Assert.Equal(new[] { "Alpha", "Charlie", "Delta" }, VisibleNames(viewModel));

        var changed = viewModel.ReorderChannel(ids["Delta"], ids["Alpha"], placeAfter: false);

        Assert.True(changed);
        Assert.Equal(
            new[] { "Delta", "Bravo", "Alpha", "Charlie", "Echo" },
            GlobalNames(sample.Library));

        viewModel.PrimaryNavigation[0].SelectCommand.Execute(null);
        Assert.Equal(new[] { "Delta", "Bravo", "Alpha", "Charlie", "Echo" }, VisibleNames(viewModel));
    }

    [Fact]
    public void Reordering_inside_favorites_and_a_search_keeps_hidden_channels_in_place()
    {
        using var sample = new Sample(
            TestData.CreateChannel("Alpha", favorite: true, sortOrder: 0, description: "space"),
            TestData.CreateChannel("Bravo", sortOrder: 1, description: "music"),
            TestData.CreateChannel("Charlie", favorite: true, sortOrder: 2, description: "space"),
            TestData.CreateChannel("Delta", sortOrder: 3, description: "other"),
            TestData.CreateChannel("Echo", favorite: true, sortOrder: 4, description: "space"));
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        viewModel.PrimaryNavigation[1].SelectCommand.Execute(null);
        Assert.Equal(new[] { "Alpha", "Charlie", "Echo" }, VisibleNames(viewModel));
        Assert.True(viewModel.ReorderChannel(ids["Echo"], ids["Alpha"], placeAfter: false));
        Assert.Equal(
            new[] { "Echo", "Bravo", "Alpha", "Delta", "Charlie" },
            GlobalNames(sample.Library));

        viewModel.PrimaryNavigation[0].SelectCommand.Execute(null);
        viewModel.SearchText = "space";
        Assert.Equal(new[] { "Echo", "Alpha", "Charlie" }, VisibleNames(viewModel));

        Assert.True(viewModel.ReorderChannel(ids["Charlie"], ids["Echo"], placeAfter: false));
        Assert.Equal(
            new[] { "Charlie", "Bravo", "Echo", "Delta", "Alpha" },
            GlobalNames(sample.Library));
    }

    [Fact]
    public void Every_other_sort_refuses_reordering_and_never_rewrites_the_rank()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var ranks = sample.Library.ToDictionary(channel => channel.Id, channel => channel.SortOrder);

        foreach (var sort in new[]
                 {
                     ChannelSortOption.NameAscending,
                     ChannelSortOption.NameDescending,
                     ChannelSortOption.HandleAscending,
                     ChannelSortOption.HandleDescending,
                     ChannelSortOption.DateAddedNewest,
                     ChannelSortOption.DateAddedOldest,
                     ChannelSortOption.Category,
                 })
        {
            viewModel.SortOption = sort;

            Assert.False(viewModel.CanReorderChannels);
            Assert.False(viewModel.ReorderChannel(ids["Delta"], ids["Alpha"], placeAfter: false));
            Assert.All(viewModel.VisibleChannels, channel => Assert.False(channel.CanReorder));
            Assert.All(
                viewModel.VisibleChannels,
                channel => Assert.Equal(
                    sample.Localization.Get("Tooltip.ReorderDisabled"),
                    channel.ReorderTooltip));
            AssertRanks(sample.Library, ranks);
        }

        viewModel.SortOption = ChannelSortOption.Personalized;

        Assert.True(viewModel.CanReorderChannels);
        Assert.All(viewModel.VisibleChannels, channel => Assert.True(channel.CanReorder));
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" },
            VisibleNames(viewModel));
    }

    [Fact]
    public void A_sidebar_category_drop_moves_the_channel_in_any_sort_and_updates_counts()
    {
        using var sample = new Sample(CreateChannels());
        var viewModel = sample.ViewModel;
        var ids = sample.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var ranks = sample.Library.ToDictionary(channel => channel.Id, channel => channel.SortOrder);

        viewModel.SortOption = ChannelSortOption.NameDescending;
        var science = Category(viewModel, BuiltInCategories.ScienceId);
        var gaming = Category(viewModel, BuiltInCategories.GamingId);
        var uncategorized = Category(viewModel, null);
        Assert.Equal(3, science.Count);
        Assert.Equal(2, gaming.Count);
        Assert.Equal(0, uncategorized.Count);

        Assert.True(viewModel.MoveChannelToCategory(ids["Alpha"], BuiltInCategories.GamingId));

        Assert.Equal(BuiltInCategories.GamingId, sample.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.Equal(2, science.Count);
        Assert.Equal(3, gaming.Count);
        AssertRanks(sample.Library, ranks);

        Assert.True(viewModel.MoveChannelToCategory(ids["Alpha"], categoryId: null));

        Assert.Null(sample.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.Equal(2, gaming.Count);
        Assert.Equal(1, uncategorized.Count);
        AssertRanks(sample.Library, ranks);

        Assert.False(viewModel.MoveChannelToCategory(ids["Alpha"], categoryId: null));
    }

    [Fact]
    public void Sample_channels_cannot_be_reordered_or_moved()
    {
        var sampleChannel = TestData.CreateChannel("Sample", sortOrder: 0);
        sampleChannel.IsSample = true;
        var real = TestData.CreateChannel("Real", sortOrder: 1);
        using var sample = new Sample(sampleChannel, real);
        var viewModel = sample.ViewModel;
        var sampleViewModel = viewModel.VisibleChannels.Single(channel => channel.IsSample);

        Assert.False(sampleViewModel.CanReorder);
        Assert.Equal(sample.Localization.Get("Tooltip.ReorderSample"), sampleViewModel.ReorderTooltip);
        Assert.False(viewModel.ReorderChannel(sampleChannel.Id, real.Id, placeAfter: false));
        Assert.False(viewModel.ReorderChannel(real.Id, sampleChannel.Id, placeAfter: false));
        Assert.False(viewModel.MoveChannelToCategory(sampleChannel.Id, BuiltInCategories.ScienceId));
    }

    private sealed class Shell : IDisposable
    {
        public Shell(params Channel[] channels)
        {
            Localization = TestData.CreateLocalization();
            LocalizationHost.Initialize(Localization);
            Library = TestData.CreateLibrary(channels);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Manager = new ChannelManager(Library, TestData.CreateCatalog(), Persistence, Avatars);
            ViewModel = TestData.CreateViewModel(
                Library,
                localization: Localization,
                channelManager: Manager);

            var settings = new SettingsViewModel(
                Localization,
                new ThemeService(new RecordingThemeApplier()),
                TestData.CreateAccent(),
                new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());

            Window = new MainWindow(
                ViewModel,
                settings,
                categoryManager: null,
                localization: Localization,
                channelManager: Manager,
                avatars: null);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public LocalizationService Localization { get; }

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public MainWindowViewModel ViewModel { get; }

        public MainWindow Window { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    [AvaloniaFact]
    public void Channel_cards_and_rows_are_drop_targets_and_carry_a_reorder_grip()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", sortOrder: 0),
            TestData.CreateChannel("Beta", sortOrder: 1));

        var cards = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToList();
        Assert.Equal(2, cards.Count);
        Assert.All(cards, card => Assert.True(DragDrop.GetAllowDrop(card)));
        Assert.All(cards, card => Assert.NotNull(CardGrip(card)));
        Assert.All(
            cards,
            card => Assert.Equal(
                shell.Localization.Get("Tooltip.ReorderChannel"),
                ToolTip.GetTip(CardGrip(card)!)));

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var rows = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelRow"))
            .ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.True(DragDrop.GetAllowDrop(row)));
        Assert.All(rows, row => Assert.NotNull(ReorderGrip(row)));
    }

    [AvaloniaFact]
    public void Grid_grip_keeps_a_small_top_gap_and_clear_space_above_the_action_icons()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", sortOrder: 0),
            TestData.CreateChannel("Beta", sortOrder: 1));
        var application = Application.Current!;

        try
        {
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                application.RequestedThemeVariant = variant;
                Dispatcher.UIThread.RunJobs();
                AssertGripSpacing(shell.Window);
            }

            shell.Localization.SetLanguage("fr");
            Dispatcher.UIThread.RunJobs();
            AssertGripSpacing(shell.Window);
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AssertGripSpacing(Window window)
    {
        var card = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        var grip = CardGrip(card);
        Assert.NotNull(grip);
        Assert.True(grip!.IsVisible);

        // Deliberate visual choice: the grip sits 6 px from the card's outer top edge
        // (1 px border + 5 px margin) and clears the highest icon below it by 21 px.
        var gripTop = grip.TranslatePoint(new Point(0, 0), card)!.Value.Y;
        Assert.Equal(6d, gripTop, 1);
        Assert.InRange(grip.Bounds.Height, 2, 4);

        var gripBottom = gripTop + grip.Bounds.Height;
        var iconTops = card.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control.IsVisible)
            .Where(control => control is PathIcon or Avalonia.Controls.Shapes.Path)
            .Select(control => control.TranslatePoint(new Point(0, 0), card))
            .Where(point => point is not null)
            .Select(point => point!.Value.Y)
            .Where(top => top >= gripBottom)
            .ToArray();

        Assert.NotEmpty(iconTops);
        Assert.Equal(21d, iconTops.Min() - gripBottom, 1);
    }

    [AvaloniaFact]
    public void Grid_cards_have_no_drag_button_and_the_grip_is_hidden_outside_personalized_sort()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", sortOrder: 0),
            TestData.CreateChannel("Beta", sortOrder: 1));

        var card = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));

        // The old reorder button is gone: no PathIcon grip inside a grid card.
        Assert.Null(ReorderGrip(card));
        var grip = CardGrip(card);
        Assert.NotNull(grip);
        Assert.True(grip!.IsVisible);

        shell.ViewModel.SortByNameAscendingCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var sortedCard = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        Assert.False(CardGrip(sortedCard)!.IsVisible);
    }

    [AvaloniaFact]
    public void Sidebar_categories_accept_channel_drops_but_all_and_favorites_do_not()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, sortOrder: 0));

        var categories = shell.Window.FindControl<ItemsControl>("CategoriesItems");
        Assert.NotNull(categories);

        var categoryRows = categories!.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("categoryRow"))
            .ToList();
        Assert.NotEmpty(categoryRows);
        Assert.All(categoryRows, row => Assert.True(DragDrop.GetAllowDrop(row)));

        var primary = shell.Window.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("nav") &&
                             button.DataContext is NavigationItemViewModel
                             {
                                 Kind: NavigationKind.AllChannels or NavigationKind.Favorites,
                             })
            .ToList();
        Assert.Equal(2, primary.Count);
        Assert.All(primary, button => Assert.False(DragDrop.GetAllowDrop(button)));
    }

    [AvaloniaFact]
    public void A_non_personalized_sort_dims_the_grip_and_explains_why()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", sortOrder: 0),
            TestData.CreateChannel("Beta", sortOrder: 1));

        shell.ViewModel.SortByNameAscendingCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        // The grid grip disappears when the order no longer follows the personalized sort.
        var cardGrips = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("dragGrip"))
            .ToList();
        Assert.Equal(2, cardGrips.Count);
        Assert.All(cardGrips, grip => Assert.False(grip.IsVisible));
        Assert.All(
            cardGrips,
            grip => Assert.Equal(
                shell.Localization.Get("Tooltip.ReorderDisabled"),
                ToolTip.GetTip(grip)));

        // The list keeps the grip slot but dims it and explains why it cannot be used.
        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var grips = shell.Window.GetVisualDescendants()
            .OfType<PathIcon>()
            .Where(icon => icon.Classes.Contains("reorderGrip"))
            .ToList();
        Assert.Equal(2, grips.Count);
        Assert.All(grips, grip => Assert.Contains("disabled", grip.Classes));
        Assert.All(
            grips,
            grip => Assert.Equal(
                shell.Localization.Get("Tooltip.ReorderDisabled"),
                ToolTip.GetTip(grip)));
    }

    [AvaloniaFact]
    public void The_shell_drop_seams_reorder_and_move_channels()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, sortOrder: 0),
            TestData.CreateChannel("Bravo", BuiltInCategories.GamingId, sortOrder: 1),
            TestData.CreateChannel("Charlie", BuiltInCategories.ScienceId, sortOrder: 2));
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        Assert.True(shell.Window.ApplyChannelReorderDrop(ids["Charlie"], ids["Alpha"], placeAfter: false));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "Charlie", "Alpha", "Bravo" }, VisibleNames(shell.ViewModel));

        var science = Category(shell.ViewModel, BuiltInCategories.ScienceId);
        var gaming = Category(shell.ViewModel, BuiltInCategories.GamingId);
        Assert.True(shell.Window.ApplyChannelCategoryDrop(ids["Alpha"], gaming));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BuiltInCategories.GamingId, shell.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.Equal(1, science.Count);
        Assert.Equal(2, gaming.Count);

        var uncategorized = Category(shell.ViewModel, null);
        Assert.True(shell.Window.ApplyChannelCategoryDrop(ids["Alpha"], uncategorized));
        Dispatcher.UIThread.RunJobs();

        Assert.Null(shell.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.Equal(1, gaming.Count);
        Assert.Equal(1, uncategorized.Count);

        shell.ViewModel.SortByNameAscendingCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(shell.Window.ApplyChannelReorderDrop(ids["Charlie"], ids["Alpha"], placeAfter: true));
    }

    [AvaloniaFact]
    public void A_channel_drop_preview_shows_one_ghost_card_at_the_target_slot()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 2));
        Dispatcher.UIThread.RunJobs();

        var ghost = Assert.Single(Ghosts(shell.Window));
        Assert.True(ghost.IsEffectivelyVisible);
        Assert.NotNull(ghost.Stroke);
        Assert.NotNull(ghost.Fill);
        Assert.NotEmpty(ghost.StrokeDashArray!);

        var card = ghost.GetVisualAncestors()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        var placeholder = Assert.IsType<ChannelViewModel>(card.DataContext);
        Assert.True(placeholder.IsDropPlaceholder);
        Assert.False(card.IsHitTestVisible);

        var cards = RealizedCards(shell.Window);
        // The dragged card leaves the layout, so the five real cards plus one ghost cell still
        // render five cards; the ghost replaces the dragged card's cell rather than adding to it.
        Assert.Equal(5, cards.Count);
        Assert.Equal(2, cards.FindIndex(channel => channel.IsDropPlaceholder));
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" }, VisibleNames(shell.ViewModel));
    }

    [AvaloniaFact]
    public void The_ghost_moves_between_slots_and_cancel_restores_the_rows()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var gridRows = shell.ViewModel.GridRows.Count;
        var listRows = shell.ViewModel.ListRows.Count;

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 1));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(Ghosts(shell.Window));

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 4));
        Dispatcher.UIThread.RunJobs();

        Assert.Single(Ghosts(shell.Window));
        Assert.Equal(4, shell.ViewModel.DropPreviewIndex);
        Assert.Equal(5, RealizedCards(shell.Window).Count);

        shell.Window.CancelChannelDropPreview();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Ghosts(shell.Window));
        Assert.False(shell.ViewModel.HasChannelDropPreview);
        Assert.Equal(-1, shell.ViewModel.DropPreviewIndex);
        Assert.Equal(gridRows, shell.ViewModel.GridRows.Count);
        Assert.Equal(listRows, shell.ViewModel.ListRows.Count);
        Assert.Equal(5, RealizedCards(shell.Window).Count);
    }

    [AvaloniaFact]
    public void The_ghost_can_reappear_after_the_pointer_leaves_the_library()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 1));
        Dispatcher.UIThread.RunJobs();
        shell.Window.CancelChannelDropPreview();
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(Ghosts(shell.Window));

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 3));
        Dispatcher.UIThread.RunJobs();

        Assert.Single(Ghosts(shell.Window));
        Assert.Equal(3, shell.ViewModel.DropPreviewIndex);
        Assert.Equal(3, RealizedCards(shell.Window).FindIndex(channel => channel.IsDropPlaceholder));
    }

    [AvaloniaFact]
    public void The_list_view_ghost_is_a_full_row_and_cancel_leaves_no_trace()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 2));
        Dispatcher.UIThread.RunJobs();

        var ghost = Assert.Single(Ghosts(shell.Window));
        var row = ghost.GetVisualAncestors()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow"));
        Assert.True(Assert.IsType<ChannelViewModel>(row.DataContext).IsDropPlaceholder);
        Assert.True(row.Bounds.Height > 40, $"ghost row collapsed to {row.Bounds.Height} px");

        shell.Window.CancelChannelDropPreview();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Ghosts(shell.Window));
        Assert.Equal(
            5,
            shell.Window.GetVisualDescendants()
                .OfType<Border>()
                .Count(border => border.Classes.Contains("channelRow")));
    }

    [AvaloniaFact]
    public void Dropping_at_a_slot_persists_the_previewed_slot_and_clears_the_ghost()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        Assert.True(shell.Window.ApplyChannelReorderDropIndex(ids["Charlie"], 0));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { "Charlie", "Alpha", "Bravo", "Delta", "Echo" },
            VisibleNames(shell.ViewModel));
        Assert.Empty(Ghosts(shell.Window));
        Assert.False(shell.ViewModel.HasChannelDropPreview);
    }

    [AvaloniaFact]
    public void The_realized_grid_geometry_maps_card_centres_and_the_ghost_gap_to_global_slots()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var scroll = shell.Window.FindControl<ScrollViewer>("GridScroll");
        Assert.NotNull(scroll);

        var cards = RealizedCardBorders(shell.Window);
        Assert.Equal(5, cards.Count);
        for (var index = 0; index < cards.Count; index++)
        {
            Assert.Equal(
                index,
                shell.Window.ComputeChannelDropSlotForTest(scroll!, CardCentre(cards[index], scroll!)));
        }

        // Just right of the third card is the start of the wrapped row.
        var third = cards[2];
        var rightOfThird = third.TranslatePoint(
            new Point(third.Bounds.Width + 40, third.Bounds.Height / 2),
            scroll!)!.Value;
        Assert.Equal(3, shell.Window.ComputeChannelDropSlotForTest(scroll!, rightOfThird));

        // Empty space below the last row clamps to the last cell, which is the final ghost gap.
        Assert.Equal(
            4,
            shell.Window.ComputeChannelDropSlotForTest(
                scroll!,
                new Point(10, scroll!.Bounds.Height + 200)));

        Assert.True(shell.Window.PreviewChannelDropAt(ids["Alpha"], 2));
        Dispatcher.UIThread.RunJobs();

        // The dragged card is removed and a single ghost occupies its cell: five cells, five cards.
        var previewCards = RealizedCardBorders(shell.Window);
        Assert.Equal(5, previewCards.Count);
        Assert.True(Assert.IsType<ChannelViewModel>(previewCards[2].DataContext).IsDropPlaceholder);
        Assert.Equal(
            2,
            shell.Window.ComputeChannelDropSlotForTest(
                scroll!,
                CardCentre(previewCards[2], scroll!)));

        // The cells after the ghost map one-to-one to their own slot, because the ghost cell is
        // itself the insertion point.
        Assert.Equal(
            3,
            shell.Window.ComputeChannelDropSlotForTest(
                scroll!,
                CardCentre(previewCards[3], scroll!)));
        Assert.Equal(
            4,
            shell.Window.ComputeChannelDropSlotForTest(
                scroll!,
                CardCentre(previewCards[4], scroll!)));
    }

    [AvaloniaFact]
    public void The_realized_list_geometry_uses_one_row_per_slot()
    {
        using var shell = new Shell(CreateChannels());

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var scroll = shell.Window.FindControl<ScrollViewer>("ListScroll");
        Assert.NotNull(scroll);
        var rows = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelRow"))
            .ToList();
        Assert.Equal(5, rows.Count);

        for (var index = 0; index < rows.Count; index++)
        {
            Assert.Equal(
                index,
                shell.Window.ComputeChannelDropSlotForTest(scroll!, CardCentre(rows[index], scroll!)));
        }

        Assert.Equal(
            4,
            shell.Window.ComputeChannelDropSlotForTest(
                scroll!,
                new Point(10, scroll!.Bounds.Height + 200)));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Pressing_any_selected_card_keeps_the_group_until_release_or_drag(int handleIndex)
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var selected = cards.Take(3).Select(card => (ChannelViewModel)card.DataContext!).ToArray();
        shell.ViewModel.SelectOnly(selected[0]);
        shell.ViewModel.ToggleSelection(selected[1]);
        shell.ViewModel.ToggleSelection(selected[2]);

        var point = CardCentre(cards[handleIndex], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Left);
        Assert.Equal(3, shell.ViewModel.SelectedCount);

        // A click without travel collapses only on release, to the handle that was pressed.
        shell.Window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shell.ViewModel.SelectedCount);
        Assert.Same(selected[handleIndex], shell.ViewModel.SelectedChannel);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Crossing_the_drag_threshold_from_any_selected_card_drags_the_whole_group(int handleIndex)
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var selected = cards.Take(3).Select(card => (ChannelViewModel)card.DataContext!).ToArray();
        shell.ViewModel.SelectOnly(selected[0]);
        shell.ViewModel.ToggleSelection(selected[1]);
        shell.ViewModel.ToggleSelection(selected[2]);

        var point = CardCentre(cards[handleIndex], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.MouseMove(new Point(point.X + 8, point.Y));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, shell.ViewModel.SelectedCount);
        Assert.Equal(
            selected.Select(channel => channel.Channel.Id),
            shell.ViewModel.BeginChannelDrag(selected[handleIndex]));
        shell.Window.MouseUp(new Point(point.X + 8, point.Y), MouseButton.Left);
    }

    [AvaloniaFact]
    public void Pressing_an_unselected_card_selects_only_that_card()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var first = (ChannelViewModel)cards[0].DataContext!;
        var target = (ChannelViewModel)cards[2].DataContext!;
        shell.ViewModel.SelectOnly(first);
        shell.ViewModel.ToggleSelection((ChannelViewModel)cards[1].DataContext!);

        var point = CardCentre(cards[2], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, shell.ViewModel.SelectedCount);
        Assert.Same(target, shell.ViewModel.SelectedChannel);
        shell.Window.MouseUp(point, MouseButton.Left);
    }

    [AvaloniaFact]
    public void Right_click_keeps_a_selected_group_and_replaces_it_on_an_unselected_card()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var first = (ChannelViewModel)cards[0].DataContext!;
        var second = (ChannelViewModel)cards[1].DataContext!;
        var third = (ChannelViewModel)cards[2].DataContext!;
        shell.ViewModel.SelectOnly(first);
        shell.ViewModel.ToggleSelection(second);

        shell.Window.MouseDown(CardCentre(cards[0], shell.Window), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, shell.ViewModel.SelectedCount);
        Assert.True(shell.ViewModel.IsSelected(first.Channel.Id));
        Assert.True(shell.ViewModel.IsSelected(second.Channel.Id));
        shell.Window.MouseUp(CardCentre(cards[0], shell.Window), MouseButton.Right);
        (cards[0].ContextFlyout as MenuFlyout)?.Hide();
        Dispatcher.UIThread.RunJobs();

        shell.Window.MouseDown(CardCentre(cards[2], shell.Window), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shell.ViewModel.SelectedCount);
        Assert.Same(third, shell.ViewModel.SelectedChannel);
        shell.Window.MouseUp(CardCentre(cards[2], shell.Window), MouseButton.Right);
    }

    [AvaloniaFact]
    public async Task A_group_payload_moves_every_selected_channel_to_a_category_in_one_save()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var data = ChannelDragPayload.Create(
            new[] { ids["Alpha"], ids["Charlie"], ids["Echo"] });

        var moved = shell.Window.ApplyChannelCategoryDrop(
            data,
            Category(shell.ViewModel, BuiltInCategories.GamingId));

        Assert.True(moved);
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" },
            VisibleNames(shell.ViewModel));
        Assert.All(
            new[] { "Alpha", "Charlie", "Echo" },
            name => Assert.Equal(
                BuiltInCategories.GamingId,
                shell.Manager.FindChannel(ids[name])!.CategoryId));
        Assert.Equal(
            BuiltInCategories.ScienceId,
            shell.Manager.FindChannel(ids["Delta"])!.CategoryId);

        await shell.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, shell.Store.SaveCount);
    }

    [AvaloniaFact]
    public void A_group_payload_can_move_the_whole_selection_to_uncategorized()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var data = ChannelDragPayload.Create(new[] { ids["Bravo"], ids["Echo"] });

        Assert.True(shell.Window.ApplyChannelCategoryDrop(
            data,
            Category(shell.ViewModel, categoryId: null)));

        Assert.Null(shell.Manager.FindChannel(ids["Bravo"])!.CategoryId);
        Assert.Null(shell.Manager.FindChannel(ids["Echo"])!.CategoryId);
        Assert.Equal(
            BuiltInCategories.ScienceId,
            shell.Manager.FindChannel(ids["Alpha"])!.CategoryId);
    }

    [AvaloniaFact]
    public void A_payload_ignores_malformed_unknown_duplicate_and_sample_entries()
    {
        var sampleChannel = TestData.CreateChannel("Sample", sortOrder: 5);
        sampleChannel.IsSample = true;
        using var shell = new Shell(CreateChannels().Append(sampleChannel).ToArray());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(
            ChannelDragPayload.Format,
            $"not-a-guid\n{ids["Alpha"]:D}\n{ids["Alpha"]:D}\n{Guid.NewGuid():D}\n{ids["Sample"]:D}\n"));

        Assert.True(shell.Window.ApplyChannelCategoryDrop(
            data,
            Category(shell.ViewModel, BuiltInCategories.GamingId)));

        Assert.Equal(
            BuiltInCategories.GamingId,
            shell.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.Equal(
            BuiltInCategories.ScienceId,
            shell.Manager.FindChannel(ids["Charlie"])!.CategoryId);
        Assert.True(shell.Manager.FindChannel(ids["Sample"])!.IsSample);
    }

    [AvaloniaFact]
    public void An_invalid_or_empty_payload_never_falls_back_to_the_pressed_item()
    {
        using var shell = new Shell(CreateChannels());
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);

        var unknownOnly = new DataTransfer();
        unknownOnly.Add(DataTransferItem.Create(ChannelDragPayload.Format, Guid.NewGuid().ToString("D")));

        Assert.False(shell.Window.ApplyChannelCategoryDrop(
            unknownOnly,
            Category(shell.ViewModel, BuiltInCategories.GamingId)));
        Assert.Equal(
            BuiltInCategories.ScienceId,
            shell.Manager.FindChannel(ids["Alpha"])!.CategoryId);
        Assert.False(shell.Window.ApplyChannelReorderDrop(unknownOnly, slot: 0));
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo" },
            VisibleNames(shell.ViewModel));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_group_payload_reorders_the_whole_selection_in_grid_and_list(bool grid)
    {
        using var shell = new Shell(CreateChannels());
        if (!grid)
        {
            shell.ViewModel.SetListViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
        }

        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var data = ChannelDragPayload.Create(new[] { ids["Bravo"], ids["Delta"] });

        Assert.True(shell.Window.ApplyChannelReorderDrop(data, slot: 4));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { "Alpha", "Charlie", "Echo", "Bravo", "Delta" },
            VisibleNames(shell.ViewModel));
        Assert.Empty(Ghosts(shell.Window));

        await shell.Manager.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, shell.Store.SaveCount);
    }

    [AvaloniaFact]
    public void A_group_payload_reorder_in_a_filtered_view_keeps_hidden_channels_in_place()
    {
        using var shell = new Shell(
            TestData.CreateChannel("Alpha", favorite: true, sortOrder: 0),
            TestData.CreateChannel("Bravo", sortOrder: 1),
            TestData.CreateChannel("Charlie", favorite: true, sortOrder: 2),
            TestData.CreateChannel("Delta", sortOrder: 3),
            TestData.CreateChannel("Echo", favorite: true, sortOrder: 4));
        shell.ViewModel.PrimaryNavigation[1].SelectCommand.Execute(null);
        var ids = shell.Library.ToDictionary(channel => channel.DisplayName, channel => channel.Id);
        var data = ChannelDragPayload.Create(new[] { ids["Alpha"], ids["Echo"] });

        Assert.True(shell.Window.ApplyChannelReorderDrop(data, slot: 1));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { "Charlie", "Alpha", "Echo" },
            VisibleNames(shell.ViewModel));
        Assert.Equal(
            new[] { "Bravo", "Delta" },
            ChannelOrdering.SortPersonalized(shell.Library)
                .Where(channel => !channel.IsFavorite)
                .Select(channel => channel.DisplayName));
    }

    [AvaloniaFact]
    public void Right_click_collective_move_down_moves_the_whole_selected_group()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var first = (ChannelViewModel)cards[0].DataContext!;
        var third = (ChannelViewModel)cards[2].DataContext!;
        shell.ViewModel.SelectOnly(first);
        shell.ViewModel.ToggleSelection(third);

        var point = CardCentre(cards[0], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, shell.ViewModel.SelectedCount);

        var menu = Assert.IsAssignableFrom<MenuFlyout>(cards[0].ContextFlyout);
        menu.ShowAt(cards[0]);
        Dispatcher.UIThread.RunJobs();
        var moveDown = menu.Items.OfType<MenuItem>()
            .Single(item => ReferenceEquals(item.Command, first.MoveDownCommand));
        Assert.True(moveDown.Command!.CanExecute(null));
        moveDown.Command.Execute(null);
        Dispatcher.UIThread.RunJobs();
        menu.Hide();
        shell.Window.MouseUp(point, MouseButton.Right);

        Assert.Equal(
            new[] { "Bravo", "Alpha", "Charlie", "Delta", "Echo" },
            VisibleNames(shell.ViewModel));
        Assert.Equal(2, shell.ViewModel.SelectedCount);
        Assert.True(shell.ViewModel.IsSelected(first.Channel.Id));
        Assert.True(shell.ViewModel.IsSelected(third.Channel.Id));
    }

    [AvaloniaFact]
    public void Right_click_collective_change_category_targets_every_selected_channel()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var first = (ChannelViewModel)cards[0].DataContext!;
        var third = (ChannelViewModel)cards[2].DataContext!;
        var fifth = (ChannelViewModel)cards[4].DataContext!;
        shell.ViewModel.SelectOnly(first);
        shell.ViewModel.ToggleSelection(third);
        shell.ViewModel.ToggleSelection(fifth);

        shell.Window.MouseDown(CardCentre(cards[0], shell.Window), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { first.Channel.Id, third.Channel.Id, fifth.Channel.Id },
            shell.Window.ResolveCategoryChangeIds(first.Channel.Id));

        var menu = Assert.IsAssignableFrom<MenuFlyout>(cards[0].ContextFlyout);
        menu.ShowAt(cards[0]);
        Dispatcher.UIThread.RunJobs();
        var changeCategory = menu.Items.OfType<MenuItem>()
            .Single(item => ReferenceEquals(item.Command, first.ChangeCategoryCommand));
        Assert.True(changeCategory.Command!.CanExecute(null));
        menu.Hide();
        shell.Window.MouseUp(CardCentre(cards[0], shell.Window), MouseButton.Right);
    }

    [AvaloniaFact]
    public void Losing_pointer_capture_does_not_collapse_a_selected_group()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var selected = cards.Take(3).Select(card => (ChannelViewModel)card.DataContext!).ToArray();
        shell.ViewModel.SelectOnly(selected[0]);
        shell.ViewModel.ToggleSelection(selected[1]);
        shell.ViewModel.ToggleSelection(selected[2]);

        var point = CardCentre(cards[1], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.NotifyPointerCaptureLostForTest();
        shell.Window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, shell.ViewModel.SelectedCount);
        Assert.All(selected, channel => Assert.True(shell.ViewModel.IsSelected(channel.Channel.Id)));
    }

    [AvaloniaFact]
    public void Window_deactivation_does_not_collapse_a_selected_group()
    {
        using var shell = new Shell(CreateChannels());
        var cards = RealizedCardBorders(shell.Window);
        var selected = cards.Take(3).Select(card => (ChannelViewModel)card.DataContext!).ToArray();
        shell.ViewModel.SelectOnly(selected[0]);
        shell.ViewModel.ToggleSelection(selected[1]);
        shell.ViewModel.ToggleSelection(selected[2]);

        var point = CardCentre(cards[2], shell.Window);
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.NotifyWindowDeactivatedForTest();
        shell.Window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, shell.ViewModel.SelectedCount);
    }

    [AvaloniaFact]
    public void The_list_scrollbar_clears_the_row_frames()
    {
        using var shell = new Shell(
            Enumerable.Range(0, 40)
                .Select(index => TestData.CreateChannel("Channel" + index, sortOrder: index))
                .ToArray());
        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var scroll = shell.Window.FindControl<ScrollViewer>("ListScroll");
        Assert.NotNull(scroll);
        var scrollbar = scroll!.GetVisualDescendants()
            .OfType<ScrollBar>()
            .Single(bar => bar.Orientation == Orientation.Vertical && bar.IsEffectivelyVisible);
        var rows = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelRow"))
            .ToList();
        Assert.NotEmpty(rows);

        var rowRight = rows.Max(row =>
            row.TranslatePoint(new Point(row.Bounds.Width, 0), scroll)!.Value.X);
        var scrollbarLeft = scrollbar.TranslatePoint(default, scroll)!.Value.X;

        Assert.True(
            scrollbarLeft >= rowRight,
            $"The list scrollbar starts at {scrollbarLeft:F1} but rows end at {rowRight:F1}.");
        Assert.DoesNotContain(
            scroll.GetVisualDescendants().OfType<ScrollBar>(),
            bar => bar.Orientation == Orientation.Horizontal && bar.IsEffectivelyVisible);
    }

    private static Point CardCentre(Control card, Visual relativeTo) =>
        card.TranslatePoint(
            new Point(card.Bounds.Width / 2, card.Bounds.Height / 2),
            relativeTo)!.Value;

    private static List<Border> RealizedCardBorders(Window window) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToList();

    private static List<Rectangle> Ghosts(Window window) =>
        window.GetVisualDescendants()
            .OfType<Rectangle>()
            .Where(rectangle =>
                rectangle.Classes.Contains("dropGhost") && rectangle.IsEffectivelyVisible)
            .ToList();

    private static List<ChannelViewModel> RealizedCards(Window window) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .Select(border => (ChannelViewModel)border.DataContext!)
            .ToList();

    private static PathIcon? ReorderGrip(Border card) =>
        card.GetVisualDescendants()
            .OfType<PathIcon>()
            .FirstOrDefault(icon => icon.Classes.Contains("reorderGrip"));

    private static Border? CardGrip(Border card) =>
        card.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("dragGrip"));
}
