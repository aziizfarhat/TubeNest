using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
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
/// Drag-and-drop against the real grid controls in both directions. The old tests fed hand-built
/// mirrored rectangles to the pure math, so they agreed with a wrong assumption. Avalonia mirrors
/// a right-to-left visual at render time; translated bounds and drag positions stay in layout
/// coordinates where X increases. These tests read <see cref="Visual.TranslatePoint"/> from the
/// realized cards and drive the real drag-over/drop handlers with window coordinates.
/// </summary>
public class RtlDragDropTests
{
    private sealed class Shell : IDisposable
    {
        public Shell(bool rightToLeft, int columns, int channelCount, int? width = null)
        {
            Localization = rightToLeft
                ? PseudoLocalization.CreateService()
                : TestData.CreateLocalization();
            LocalizationHost.Initialize(Localization);

            var channels = Enumerable.Range(0, channelCount)
                .Select(index => TestData.CreateChannel(
                    "Channel" + index.ToString("00"),
                    categoryId: index % 2 == 0 ? BuiltInCategories.ScienceId : BuiltInCategories.GamingId,
                    sortOrder: index,
                    description: index % 2 == 0 ? "space" : "music"))
                .ToArray();
            Library = TestData.CreateLibrary(channels);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Manager = new ChannelManager(Library, TestData.CreateCatalog(), Persistence, Avatars);
            ViewModel = TestData.CreateViewModel(
                Library,
                localization: Localization,
                channelManager: Manager);
            Settings = new SettingsViewModel(
                Localization,
                new ThemeService(new RecordingThemeApplier()),
                TestData.CreateAccent(),
                new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());

            Window = new MainWindow(
                ViewModel,
                Settings,
                categoryManager: null,
                localization: Localization,
                channelManager: Manager,
                avatars: null)
            {
                Width = width ?? Math.Max(900, 400 + (columns * 250)),
                Height = 900,
            };
            Window.Show();
            Dispatcher.UIThread.RunJobs();

            // The window width chooses the same count in production, but setting it explicitly
            // also covers the single-column case below the window minimum.
            ViewModel.GridColumns = columns;
            Dispatcher.UIThread.RunJobs();

            Scroll = Window.FindControl<ScrollViewer>("GridScroll")!;
            Items = Assert.IsAssignableFrom<ItemsControl>(Scroll.Content);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public LocalizationService Localization { get; }

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public MainWindowViewModel ViewModel { get; }

        public SettingsViewModel Settings { get; }

        public MainWindow Window { get; }

        public ScrollViewer Scroll { get; }

        public ItemsControl Items { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static List<Border> Cards(Shell shell) =>
        shell.Items.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToList();

    private static List<Rectangle> Ghosts(Window window) =>
        window.GetVisualDescendants()
            .OfType<Rectangle>()
            .Where(rectangle =>
                rectangle.Classes.Contains("dropGhost") && rectangle.IsEffectivelyVisible)
            .ToList();

    private static Border GhostCard(Window window)
    {
        var ghost = Assert.Single(Ghosts(window));
        return ghost.GetVisualAncestors()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
    }

    private static Point CellCentreLocal(Point first, double width, double height, double pitchX, double pitchY, int columns, int index)
    {
        var column = index % columns;
        var row = index / columns;
        return new Point(
            first.X + (column * pitchX) + (width / 2),
            first.Y + (row * pitchY) + (height / 2));
    }

    private static Point CellOriginLocal(Point first, double pitchX, double pitchY, int columns, int index) =>
        new(
            first.X + ((index % columns) * pitchX),
            first.Y + ((index / columns) * pitchY));

    private static Point InWindow(ItemsControl items, Window window, Point local) =>
        items.TranslatePoint(local, window)
        ?? throw new InvalidOperationException("The grid content is not connected to the window.");

    private static void AssertClose(double expected, double actual, string what)
    {
        Assert.True(
            Math.Abs(expected - actual) <= 0.75,
            $"{what}: expected {expected:0.##} but was {actual:0.##}.");
    }

    private static void AssertGhostAtCell(
        Shell shell,
        Point first,
        double width,
        double height,
        double pitchX,
        double pitchY,
        int columns,
        int slot,
        string scenario)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(slot, shell.ViewModel.DropPreviewIndex);

        var ghostCard = GhostCard(shell.Window);
        var ghostCentre = ghostCard.TranslatePoint(
            new Point(ghostCard.Bounds.Width / 2, ghostCard.Bounds.Height / 2),
            shell.Window)!.Value;
        var expected = InWindow(
            shell.Items,
            shell.Window,
            CellCentreLocal(first, width, height, pitchX, pitchY, columns, slot));

        AssertClose(expected.X, ghostCentre.X, $"{scenario}: ghost X");
        AssertClose(expected.Y, ghostCentre.Y, $"{scenario}: ghost Y");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_pointer_position_maps_to_the_visual_cell(bool rightToLeft)
    {
        foreach (var columns in new[] { 1, 2, 3, 4, 5 })
        {
            var count = (columns * 2) + 1;
            using var shell = new Shell(rightToLeft, columns, count);
            var window = shell.Window;
            var items = shell.Items;
            var scroll = shell.Scroll;

            Assert.Equal(columns, shell.ViewModel.GridColumns);
            var cards = Cards(shell);
            Assert.Equal(count, cards.Count);

            var first = cards[0].TranslatePoint(default, items);
            Assert.NotNull(first);
            var width = cards[0].Bounds.Width;
            var height = cards[0].Bounds.Height;
            var pitchX = width + cards[0].Margin.Right;
            var pitchY = height + cards[0].Margin.Bottom;
            var dragged = shell.ViewModel.VisibleChannels[0].Channel.Id;

            // Every realized card sits on the uniform cell the point math assumes.
            for (var index = 0; index < cards.Count; index++)
            {
                var actual = cards[index].TranslatePoint(default, items)!.Value;
                var expected = CellOriginLocal(first.Value, pitchX, pitchY, columns, index);
                AssertClose(expected.X, actual.X, $"{columns} columns, card {index} X");
                AssertClose(expected.Y, actual.Y, $"{columns} columns, card {index} Y");
            }

            // Cell centres: continuous movement, the slot follows the pointer one cell at a time.
            for (var index = 0; index < count; index++)
            {
                var point = InWindow(
                    items,
                    window,
                    CellCentreLocal(first.Value, width, height, pitchX, pitchY, columns, index));
                var slot = window.DragOverForTest(scroll, new[] { dragged }, point);

                Assert.Equal(index, slot);
                AssertGhostAtCell(
                    shell, first.Value, width, height, pitchX, pitchY, columns, index,
                    $"{columns} columns, rightToLeft={rightToLeft}, centre {index}");
            }

            // Gaps between two neighbours in the same row.
            for (var index = 0; index < count - 1; index++)
            {
                if (index % columns == columns - 1)
                {
                    continue;
                }

                window.CancelChannelDropPreview();
            Dispatcher.UIThread.RunJobs();
                var gap = InWindow(
                    items,
                    window,
                    new Point(
                        first.Value.X + (((index % columns) + 1) * pitchX) - 8,
                        first.Value.Y + ((index / columns) * pitchY) + (height / 2)));
                var slot = window.DragOverForTest(scroll, new[] { dragged }, gap);

                Assert.Equal(index + 1, slot);
                AssertGhostAtCell(
                    shell, first.Value, width, height, pitchX, pitchY, columns, slot,
                    $"{columns} columns, rightToLeft={rightToLeft}, gap {index}");
            }

            window.CancelChannelDropPreview();
            Dispatcher.UIThread.RunJobs();

            // Bounds and pointer share the layout space: X grows from the layout-leading edge.
            // In RTL the framework draws cell 0 on the right, but the coordinate that selects it
            // is still the smallest X, so the same edge assertions hold in both directions.
            var layoutBeforeRow = first.Value.X - 50;
            var layoutAfterRow = first.Value.X + ((columns - 1) * pitchX) + width + 50;
            var rowCentreY = first.Value.Y + (height / 2);
            var leading = window.DragOverForTest(
                scroll,
                new[] { dragged },
                InWindow(items, window, new Point(layoutBeforeRow, rowCentreY)));
            Assert.Equal(0, leading);
            AssertGhostAtCell(
                shell, first.Value, width, height, pitchX, pitchY, columns, 0,
                $"{columns} columns, rightToLeft={rightToLeft}, before row");

            window.CancelChannelDropPreview();
            Dispatcher.UIThread.RunJobs();
            var trailing = window.DragOverForTest(
                scroll,
                new[] { dragged },
                InWindow(items, window, new Point(layoutAfterRow, rowCentreY)));
            Assert.Equal(columns, trailing);
            AssertGhostAtCell(
                shell, first.Value, width, height, pitchX, pitchY, columns, trailing,
                $"{columns} columns, rightToLeft={rightToLeft}, after row");

            // Empty space below the last row appends: the final ghost gap.
            window.CancelChannelDropPreview();
            Dispatcher.UIThread.RunJobs();
            var rows = (count + columns - 1) / columns;
            var below = InWindow(
                items,
                window,
                new Point(
                    first.Value.X + 40,
                    first.Value.Y + (rows * pitchY) + 100));
            var appended = window.DragOverForTest(scroll, new[] { dragged }, below);
            Assert.Equal(count - 1, appended);
            AssertGhostAtCell(
                shell, first.Value, width, height, pitchX, pitchY, columns, appended,
                $"{columns} columns, rightToLeft={rightToLeft}, below last row");

            window.EndChannelDragForTest();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_actual_drop_persists_exactly_the_previewed_slot(bool rightToLeft)
    {
        foreach (var columns in new[] { 2, 3 })
        {
            var count = (columns * 2) + 1;
            using var shell = new Shell(rightToLeft, columns, count);
            var window = shell.Window;
            var items = shell.Items;
            var cards = Cards(shell);
            var first = cards[0].TranslatePoint(default, items)!.Value;
            var width = cards[0].Bounds.Width;
            var height = cards[0].Bounds.Height;
            var pitchX = width + cards[0].Margin.Right;
            var pitchY = height + cards[0].Margin.Bottom;
            var dragged = shell.ViewModel.VisibleChannels[0];
            var target = Math.Min(count - 2, columns + 1);
            var point = InWindow(
                items,
                window,
                CellCentreLocal(first, width, height, pitchX, pitchY, columns, target));

            var preview = window.DragOverForTest(
                shell.Scroll,
                new[] { dragged.Channel.Id },
                point);
            Assert.Equal(target, preview);
            Dispatcher.UIThread.RunJobs();

            var expected = shell.ViewModel.VisibleChannels
                .Select(channel => channel.DisplayName)
                .ToList();
            expected.Remove(dragged.DisplayName);
            expected.Insert(preview, dragged.DisplayName);

            Assert.True(window.DropForTest(
                shell.Scroll,
                new[] { dragged.Channel.Id },
                point));
            Dispatcher.UIThread.RunJobs();

            Assert.Empty(Ghosts(window));
            Assert.Equal(
                expected,
                shell.ViewModel.VisibleChannels.Select(channel => channel.DisplayName));
            Assert.Equal(
                expected,
                ChannelOrdering.SortPersonalized(shell.Library)
                    .Select(channel => channel.DisplayName));

            await shell.Manager.FlushAsync(TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public void A_scrolled_rtl_grid_maps_the_pointer_to_the_cell_under_it()
    {
        using var shell = new Shell(rightToLeft: true, columns: 3, channelCount: 30);

        // Scroll the content so the pointer-to-content transform has to include the offset and
        // the RTL scrollbar placement. The same window point must still resolve to the visible
        // cell drawn under it.
        shell.Scroll.Offset = new Vector(0, 300);
        Dispatcher.UIThread.RunJobs();

        var cards = Cards(shell);
        Assert.True(cards.Count >= 3);
        var card = cards[cards.Count / 2];
        var channel = Assert.IsType<ChannelViewModel>(card.DataContext);
        var index = shell.ViewModel.VisibleChannels
            .Select((item, position) => (item, position))
            .Single(pair => ReferenceEquals(pair.item, channel))
            .position;

        // Drag the last channel so removing it cannot shift any earlier cell index.
        var dragged = shell.ViewModel.VisibleChannels[^1].Channel.Id;
        Assert.NotEqual(dragged, channel.Channel.Id);

        var point = card.TranslatePoint(
            new Point(card.Bounds.Width / 2, card.Bounds.Height / 2),
            shell.Window)!.Value;

        Assert.Equal(index, shell.Window.DragOverForTest(shell.Scroll, new[] { dragged }, point));
        Dispatcher.UIThread.RunJobs();

        // The ghost occupies the pointer cell, so its visual centre is the pointer itself.
        var ghostCard = GhostCard(shell.Window);
        var ghostCentre = ghostCard.TranslatePoint(
            new Point(ghostCard.Bounds.Width / 2, ghostCard.Bounds.Height / 2),
            shell.Window)!.Value;
        AssertClose(point.X, ghostCentre.X, "scrolled RTL ghost X");
        AssertClose(point.Y, ghostCentre.Y, "scrolled RTL ghost Y");

        shell.Window.EndChannelDragForTest();
    }

    [AvaloniaFact]
    public void A_filtered_rtl_grid_maps_every_visible_cell()
    {
        using var shell = new Shell(rightToLeft: true, columns: 3, channelCount: 11);
        shell.ViewModel.SearchText = "space";
        Dispatcher.UIThread.RunJobs();

        var visible = shell.ViewModel.VisibleChannels.Count;
        Assert.True(visible is > 1 and < 11);

        var cards = Cards(shell);
        Assert.Equal(visible, cards.Count);
        var first = cards[0].TranslatePoint(default, shell.Items)!.Value;
        var width = cards[0].Bounds.Width;
        var height = cards[0].Bounds.Height;
        var pitchX = width + cards[0].Margin.Right;
        var pitchY = height + cards[0].Margin.Bottom;
        var dragged = shell.ViewModel.VisibleChannels[0].Channel.Id;

        for (var index = 0; index < visible; index++)
        {
            var point = InWindow(
                shell.Items,
                shell.Window,
                CellCentreLocal(first, width, height, pitchX, pitchY, 3, index));
            Assert.Equal(
                index,
                shell.Window.DragOverForTest(shell.Scroll, new[] { dragged }, point));
            AssertGhostAtCell(
                shell, first, width, height, pitchX, pitchY, 3, index,
                $"filtered RTL centre {index}");
        }

        shell.Window.EndChannelDragForTest();
    }

    [AvaloniaFact]
    public void A_group_drag_shows_one_badge_ghost_at_the_rtl_cell_and_the_ghost_hides_over_the_sidebar()
    {
        using var shell = new Shell(rightToLeft: true, columns: 3, channelCount: 11);
        var cards = Cards(shell);
        var first = cards[0].TranslatePoint(default, shell.Items)!.Value;
        var width = cards[0].Bounds.Width;
        var height = cards[0].Bounds.Height;
        var pitchX = width + cards[0].Margin.Right;
        var pitchY = height + cards[0].Margin.Bottom;

        var dragged = new[]
        {
            shell.ViewModel.VisibleChannels[0].Channel.Id,
            shell.ViewModel.VisibleChannels[2].Channel.Id,
        };
        var target = 4;
        var point = InWindow(
            shell.Items,
            shell.Window,
            CellCentreLocal(first, width, height, pitchX, pitchY, 3, target));

        Assert.Equal(target, shell.Window.DragOverForTest(shell.Scroll, dragged, point));
        Dispatcher.UIThread.RunJobs();

        var ghostCard = GhostCard(shell.Window);
        var ghost = Assert.IsType<ChannelViewModel>(ghostCard.DataContext);
        Assert.True(ghost.ShowDropCount);
        Assert.Equal(2, ghost.DropCount);

        var badge = ghostCard.GetVisualDescendants()
            .OfType<Border>()
            .Single(border => border.Classes.Contains("dropCountBadge"));
        Assert.True(badge.IsEffectivelyVisible);
        var badgeOrigin = badge.TranslatePoint(default, ghostCard)!.Value;
        Assert.True(badgeOrigin.X >= -0.5);
        Assert.True(badgeOrigin.X + badge.Bounds.Width <= ghostCard.Bounds.Width + 0.5);
        Assert.True(badgeOrigin.Y + badge.Bounds.Height <= ghostCard.Bounds.Height + 0.5);

        // Hovering a sidebar category hides the grid ghost while showing the category target.
        var gaming = shell.ViewModel.Categories.Single(
            item => item.CategoryId == BuiltInCategories.GamingId);
        Assert.True(shell.Window.CategoryDragOverForTest(gaming, dragged));
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(Ghosts(shell.Window));
        Assert.True(gaming.IsDropTarget);

        // Moving back over the grid brings the ghost back at the pointer cell.
        Assert.Equal(
            target,
            shell.Window.DragOverForTest(shell.Scroll, dragged, point));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(Ghosts(shell.Window));

        // The category drop itself clears the ghost and moves every payload channel.
        Assert.True(shell.Window.ApplyChannelCategoryDrop(dragged, gaming));
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(Ghosts(shell.Window));
        Assert.All(
            dragged,
            id => Assert.Equal(BuiltInCategories.GamingId, shell.Manager.FindChannel(id)!.CategoryId));
    }

    [AvaloniaFact]
    public void Escape_and_an_outside_drop_clear_the_rtl_ghost_without_reordering()
    {
        using var shell = new Shell(rightToLeft: true, columns: 3, channelCount: 8);
        var cards = Cards(shell);
        var first = cards[0].TranslatePoint(default, shell.Items)!.Value;
        var width = cards[0].Bounds.Width;
        var height = cards[0].Bounds.Height;
        var point = InWindow(
            shell.Items,
            shell.Window,
            CellCentreLocal(first, width, height, width + cards[0].Margin.Right, height + cards[0].Margin.Bottom, 3, 2));
        var dragged = shell.ViewModel.VisibleChannels[0].Channel.Id;
        var original = shell.ViewModel.VisibleChannels
            .Select(channel => channel.DisplayName)
            .ToArray();

        Assert.Equal(2, shell.Window.DragOverForTest(shell.Scroll, new[] { dragged }, point));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(Ghosts(shell.Window));

        shell.Window.CancelChannelDropPreview();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Ghosts(shell.Window));
        Assert.False(shell.ViewModel.HasChannelDropPreview);
        Assert.Equal(
            original,
            shell.ViewModel.VisibleChannels.Select(channel => channel.DisplayName));
    }

    [AvaloniaFact]
    public void A_resize_mid_drag_rebuilds_the_rtl_capture_for_the_new_column_count()
    {
        using var shell = new Shell(rightToLeft: true, columns: 3, channelCount: 8);
        var cards = Cards(shell);
        var first = cards[0].TranslatePoint(default, shell.Items)!.Value;
        var width = cards[0].Bounds.Width;
        var height = cards[0].Bounds.Height;
        var pitchX = width + cards[0].Margin.Right;
        var pitchY = height + cards[0].Margin.Bottom;
        var dragged = shell.ViewModel.VisibleChannels[0].Channel.Id;
        var point = InWindow(
            shell.Items,
            shell.Window,
            CellCentreLocal(first, width, height, pitchX, pitchY, 3, 4));

        Assert.Equal(4, shell.Window.DragOverForTest(shell.Scroll, new[] { dragged }, point));
        Dispatcher.UIThread.RunJobs();
        Assert.Single(Ghosts(shell.Window));

        // Narrow the window: the real SizeChanged path invalidates the capture and the ghost.
        shell.Window.Width = 950;
        Dispatcher.UIThread.RunJobs();
        Assert.True(shell.ViewModel.GridColumns < 3);
        Assert.Empty(Ghosts(shell.Window));

        var rebuilt = Cards(shell);
        var newFirst = rebuilt[0].TranslatePoint(default, shell.Items)!.Value;
        var columns = shell.ViewModel.GridColumns;
        var rebuiltPoint = InWindow(
            shell.Items,
            shell.Window,
            CellCentreLocal(
                newFirst, width, height,
                width + rebuilt[0].Margin.Right,
                height + rebuilt[0].Margin.Bottom,
                columns,
                2));

        Assert.Equal(2, shell.Window.DragOverForTest(shell.Scroll, new[] { dragged }, rebuiltPoint));
        Dispatcher.UIThread.RunJobs();
        AssertGhostAtCell(
            shell, newFirst, width, height,
            width + rebuilt[0].Margin.Right,
            height + rebuilt[0].Margin.Bottom,
            columns, 2, "resized RTL grid");
    }
}
