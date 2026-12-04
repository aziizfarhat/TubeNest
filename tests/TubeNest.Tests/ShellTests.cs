using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Boots the real shell in a headless Avalonia host. These tests prove that bindings,
/// the localization markup extension and the theme resources work end to end.
/// </summary>
public class ShellTests
{
    /// <summary>A shell with a controlled library, so tests do not depend on the Debug seed.</summary>
    private sealed class ShellHost : IDisposable
    {
        public ShellHost(bool isDevelopmentSeed, params Channel[] channels)
        {
            Localization = TestData.CreateLocalization();
            LocalizationHost.Initialize(Localization);

            ViewModel = TestData.CreateViewModel(
                TestData.CreateLibrary(channels),
                localization: Localization,
                isDevelopmentSeed: isDevelopmentSeed);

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

        public MainWindow Window { get; }

        public MainWindowViewModel ViewModel { get; }

        public LocalizationService Localization { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
        }
    }

    private static ServiceProvider BuildServices(TempDirectory temp) =>
        CompositionRoot.Build(new CompositionRootOptions
        {
            DataDirectory = temp.Path,
            UseDevelopmentSeedData = false,
        });

    private static MainWindow OpenSeededShell(ServiceProvider services)
    {
        var window = services.GetRequiredService<MainWindow>();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaFact]
    public void Localized_text_updates_in_the_live_view_when_the_language_changes()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);

        var title = window.FindControl<TextBlock>("HeaderTitle");
        Assert.NotNull(title);
        Assert.Equal("All Channels", title!.Text);

        services.GetRequiredService<ILocalizationService>().SetLanguage("fr");

        Assert.Equal("Toutes les chaînes", title.Text);

        window.Close();
    }

    [AvaloniaFact]
    public void Grid_and_list_views_share_the_same_channel_source()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", sortOrder: 0),
            TestData.CreateChannel("Beta", sortOrder: 1));

        var grid = shell.Window.FindControl<ItemsControl>("GridItems");
        var list = shell.Window.FindControl<ItemsControl>("ListItems");

        Assert.NotNull(grid);
        Assert.NotNull(list);
        Assert.Same(shell.ViewModel.GridRows, grid!.ItemsSource);
        Assert.Same(shell.ViewModel.ListRows, list!.ItemsSource);
        Assert.Equal(2, shell.ViewModel.VisibleChannels.Count);
        Assert.Equal(
            new[] { "Alpha", "Beta" },
            shell.ViewModel.GridRows
                .SelectMany(row => row.Channels)
                .Select(item => item.DisplayName));
        Assert.Equal(
            new[] { "Alpha", "Beta" },
            shell.ViewModel.VisibleGroups.SelectMany(group => group.Channels).Select(item => item.DisplayName));
    }

    [AvaloniaFact]
    public void View_switch_shows_one_presentation_at_a_time()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));

        var gridScroll = shell.Window.FindControl<ScrollViewer>("GridScroll");
        var listScroll = shell.Window.FindControl<ScrollViewer>("ListScroll");
        Assert.NotNull(gridScroll);
        Assert.NotNull(listScroll);
        Assert.True(gridScroll!.IsVisible);
        Assert.False(listScroll!.IsVisible);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(gridScroll.IsVisible);
        Assert.True(listScroll.IsVisible);

        shell.ViewModel.SetGridViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(gridScroll.IsVisible);
        Assert.False(listScroll.IsVisible);
    }

    [AvaloniaFact]
    public void Sidebar_lists_the_built_in_categories_and_uncategorized()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        var categories = window.FindControl<ItemsControl>("CategoriesItems");
        Assert.NotNull(categories);

        var items = categories!.ItemsSource!.Cast<NavigationItemViewModel>().ToArray();
        Assert.Equal(viewModel.Categories.Count, items.Length);
        Assert.Equal(BuiltInCategories.Create().Count + 1, items.Length);
        Assert.Equal("Gaming", items[0].DisplayName);
        Assert.Null(items[^1].CategoryId);
        Assert.Equal("Uncategorized", items[^1].DisplayName);

        window.Close();
    }

    [AvaloniaFact]
    public void Sidebar_footer_pins_settings_and_about_below_the_scrolling_categories()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", BuiltInCategories.CookingId));

        var window = shell.Window;
        var footer = window.FindControl<Border>("SidebarFooter");
        var settings = window.FindControl<Button>("SettingsButton");
        var about = window.FindControl<Button>("AboutButton");
        var scroll = window.FindControl<ScrollViewer>("CategoriesScroll");
        Assert.NotNull(footer);
        Assert.NotNull(settings);
        Assert.NotNull(about);
        Assert.NotNull(scroll);

        Assert.True(settings!.Bounds.Height > 0);
        Assert.True(about!.Bounds.Height > 0);
        Assert.Equal(ScrollBarVisibility.Auto, scroll!.VerticalScrollBarVisibility);
        Assert.Same(shell.ViewModel.OpenAboutCommand, about.Command);

        var footerTop = footer!.TranslatePoint(new Point(0, 0), window);
        var scrollBottom = scroll.TranslatePoint(new Point(0, scroll.Bounds.Height), window);
        Assert.NotNull(footerTop);
        Assert.NotNull(scrollBottom);
        Assert.True(
            footerTop!.Value.Y >= scrollBottom!.Value.Y - 0.5,
            "The footer must sit below the category viewport and stay pinned.");

        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Assert.True(Application.Current!.TryGetResource("SidebarFooterBrush", variant, out var brush));
            Assert.IsAssignableFrom<ISolidColorBrush>(brush);
        }

        var requested = 0;
        shell.ViewModel.AboutRequested += (_, _) => requested++;
        about.Command!.Execute(about.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, requested);
    }

    [AvaloniaFact]
    public void Grid_and_list_action_icons_share_one_vertical_centre()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", favorite: true));
        var application = Application.Current!;

        try
        {
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                application.RequestedThemeVariant = variant;
                Dispatcher.UIThread.RunJobs();

                // The grid star is deliberately raised 2 px for optical alignment.
                AssertActionRowCentres(shell.Window, "channelCard", starRaise: 2);
            }

            shell.Localization.SetLanguage("fr");
            Dispatcher.UIThread.RunJobs();
            AssertActionRowCentres(shell.Window, "channelCard", starRaise: 2);

            shell.ViewModel.SetListViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            AssertActionRowCentres(shell.Window, "channelRow", starRaise: 0);
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AssertActionRowCentres(Window window, string containerClass, double starRaise)
    {
        var container = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains(containerClass));

        var controls = new Control[]
        {
            container.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("favoriteStar")),
            container.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("channelOpen")),
            container.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.Classes.Contains("channelMenu")),
        };

        var centres = controls
            .Select(control => control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                container))
            .Select(point => point!.Value.Y)
            .ToArray();

        Assert.All(controls, control => Assert.True(control.Bounds.Width > 0 && control.Bounds.Height > 0));
        Assert.All(controls, control => Assert.Equal(26d, control.Bounds.Width, 1));
        Assert.All(controls, control => Assert.Equal(26d, control.Bounds.Height, 1));
        Assert.InRange(centres[2], centres[1] - 1, centres[1] + 1);

        // The star keeps its 26 x 26 hit area but sits `starRaise` px higher than the others.
        var expectedStarCentre = centres[1] - starRaise;
        Assert.InRange(centres[0], expectedStarCentre - 1, expectedStarCentre + 1);
    }

    [AvaloniaFact]
    public void Main_window_uses_the_application_logo_as_its_icon()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false);

        Assert.NotNull(shell.Window.Icon);
    }

    [AvaloniaFact]
    public void Selecting_navigation_updates_the_header()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        viewModel.PrimaryNavigation[1].SelectCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var title = window.FindControl<TextBlock>("HeaderTitle");
        var subtitle = window.FindControl<TextBlock>("HeaderSubtitle");
        Assert.NotNull(title);
        Assert.NotNull(subtitle);
        Assert.Equal("Favorites", title!.Text);
        Assert.Equal(viewModel.HeaderSubtitle, subtitle!.Text);

        window.Close();
    }

    [AvaloniaFact]
    public void Selection_is_reflected_in_the_shared_collection()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));

        var first = shell.ViewModel.VisibleChannels[0];
        shell.ViewModel.SelectedChannel = first;
        Dispatcher.UIThread.RunJobs();

        Assert.True(first.IsSelected);
        Assert.Same(first, shell.ViewModel.SelectedChannel);
    }

    [AvaloniaFact]
    public void Arabic_channel_text_renders_right_to_left_with_ellipsis()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("قرية الجدة", handle: "@قريةالجدة"),
            TestData.CreateChannel("Astro Fécond", handle: "@AstroFécond"));

        var window = shell.Window;
        var name = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == "قرية الجدة");

        Assert.Equal(FlowDirection.RightToLeft, name.FlowDirection);
        Assert.Equal(TextTrimming.CharacterEllipsis, name.TextTrimming);

        var tip = Assert.IsType<TextBlock>(ToolTip.GetTip(name));
        Assert.Equal(FlowDirection.RightToLeft, tip.FlowDirection);

        var latin = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == "Astro Fécond");
        Assert.Equal(FlowDirection.LeftToRight, latin.FlowDirection);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var handle = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == "@قريةالجدة");
        Assert.Equal(FlowDirection.RightToLeft, handle.FlowDirection);
        Assert.Equal(TextAlignment.Right, handle.TextAlignment);

        var latinName = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(text => text.Text == "Astro Fécond");
        Assert.Equal(FlowDirection.LeftToRight, latinName.FlowDirection);
    }

    [AvaloniaFact]
    public void Search_is_enabled_and_explains_what_it_searches()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);

        var search = window.FindControl<ClearableSearchBox>("ChannelSearchBox");
        var addChannel = window.FindControl<Button>("AddChannelButton");
        Assert.NotNull(search);
        Assert.NotNull(addChannel);

        Assert.True(search!.Input.IsEnabled);
        Assert.Equal(
            "Search by name, handle, description or notes (Ctrl+F).",
            ToolTip.GetTip(search.Input));

        Assert.True(addChannel!.IsEnabled);
        Assert.Equal("Add a channel manually (Ctrl+N).", ToolTip.GetTip(addChannel));

        window.Close();
    }

    [AvaloniaFact]
    public void The_add_button_is_disabled_without_a_channel_manager()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false);

        var addChannel = shell.Window.FindControl<Button>("AddChannelButton");

        Assert.NotNull(addChannel);
        Assert.False(addChannel!.IsEnabled);
    }

    [AvaloniaFact]
    public void Toolbar_controls_never_overlap_and_the_search_reflows_at_every_width()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));
        var window = shell.Window;
        var originalMinWidth = window.MinWidth;
        var searchWidths = new Dictionary<double, double>();

        try
        {
            // The headless host does not resize the same way as a desktop window, so exercise
            // 800 px explicitly instead of relying on MinWidth to clamp it.
            window.MinWidth = 0;

            foreach (var language in new[] { "en", "fr" })
            {
                shell.Localization.SetLanguage(language);
                foreach (var width in new[] { 800d, 900d, 1000d, 1100d, 1200d, 1400d })
                {
                    window.Width = width;
                    Dispatcher.UIThread.RunJobs();

                    AssertToolbarLayout(window, width);
                    searchWidths[width] = window.FindControl<Grid>("SearchHost")!.Bounds.Width;
                }
            }
        }
        finally
        {
            window.MinWidth = originalMinWidth;
            window.Width = 1240;
            Dispatcher.UIThread.RunJobs();
        }

        // With labels visible, the flexible search column gives up width first.
        Assert.True(
            searchWidths[1100] < searchWidths[1400],
            $"Search should shrink before the labels collapse ({searchWidths[1100]} vs {searchWidths[1400]}).");
    }

    [AvaloniaFact]
    public void Minimum_width_keeps_the_sidebar_and_two_grid_cards_usable()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));
        var window = shell.Window;

        window.Width = window.MinWidth;
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.Bounds.Width >= window.MinWidth - 0.5);
        AssertToolbarLayout(window, window.MinWidth);

        var cards = window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToList();
        Assert.Equal(2, cards.Count);

        var tops = cards
            .Select(card => card.TranslatePoint(new Point(0, 0), window)!.Value.Y)
            .ToArray();
        Assert.InRange(tops[1], tops[0] - 1, tops[0] + 1);

        var scroll = window.FindControl<ScrollViewer>("GridScroll");
        Assert.NotNull(scroll);
        var scrollOrigin = scroll!.TranslatePoint(new Point(0, 0), window)!.Value;
        var scrollRect = new Rect(scrollOrigin, scroll.Bounds.Size);
        Assert.All(cards, card =>
        {
            var rect = BoundsInWindow(card, window);
            Assert.True(
                rect.Left >= scrollRect.Left - 0.5 && rect.Right <= scrollRect.Right + 0.5,
                $"Card {rect} escapes the library viewport {scrollRect}.");
        });

        var footer = window.FindControl<Border>("SidebarFooter");
        Assert.NotNull(footer);
        Assert.True(BoundsInWindow(footer!, window).Right <= window.Bounds.Width + 0.5);
    }

    private static void AssertToolbarLayout(Window window, double requestedWidth)
    {
        var search = window.FindControl<Grid>("SearchHost");
        var add = window.FindControl<Button>("AddChannelButton");
        var view = window.FindControl<Border>("ViewSwitch");
        var sort = window.FindControl<Button>("SortButton");
        Assert.NotNull(search);
        Assert.NotNull(add);
        Assert.NotNull(view);
        Assert.NotNull(sort);

        // The old toolbar refresh button is gone; refresh lives in every channel menu.
        Assert.Null(window.FindControl<Button>("RefreshMetadataButton"));

        var controls = new Control[] { search!, add!, view!, sort! };
        var rects = controls.Select(control => BoundsInWindow(control, window)).ToArray();

        for (var i = 0; i < rects.Length; i++)
        {
            for (var j = i + 1; j < rects.Length; j++)
            {
                Assert.False(
                    Overlaps(rects[i], rects[j]),
                    $"{controls[i].Name} overlaps {controls[j].Name} at {requestedWidth} px.");
            }
        }

        Assert.All(rects, rect => Assert.True(
            rect.Left >= -0.5 && rect.Right <= window.Bounds.Width + 0.5,
            $"Toolbar control {rect} escapes the {window.Bounds.Width} px window at {requestedWidth} px."));

        Assert.InRange(search!.Bounds.Width, 180 - 0.5, 420 + 0.5);

        var compact = window.Classes.Contains("compact");
        Assert.Equal(requestedWidth < 1100, compact);

        var labels = controls
            .Skip(1)
            .SelectMany(control => control.GetVisualDescendants().OfType<TextBlock>())
            .Where(label => label.Classes.Contains("toolbarLabel"))
            .ToList();
        Assert.Equal(2, labels.Count);
        Assert.All(labels, label => Assert.Equal(!compact, label.IsVisible));

        // The library viewport reflows with the window: content minus sidebar and padding.
        var library = window.FindControl<ScrollViewer>("GridScroll");
        Assert.NotNull(library);
        Assert.True(
            Math.Abs(library!.Bounds.Width - (window.Bounds.Width - 282 - 56)) <= 1.5,
            $"Library width {library.Bounds.Width} does not follow the {window.Bounds.Width} px window.");
    }

    private static Rect BoundsInWindow(Control control, Window window)
    {
        var origin = control.TranslatePoint(new Point(0, 0), window);
        Assert.NotNull(origin);
        return new Rect(origin!.Value, control.Bounds.Size);
    }

    private static bool Overlaps(Rect a, Rect b) =>
        a.Left < b.Right - 0.5 &&
        b.Left < a.Right - 0.5 &&
        a.Top < b.Bottom - 0.5 &&
        b.Top < a.Bottom - 0.5;

    [AvaloniaFact]
    public void Refresh_metadata_is_reachable_from_the_card_row_and_three_dot_menus()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"));

        var window = shell.Window;
        var card = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        AssertRefreshMenuItem(Assert.IsAssignableFrom<MenuFlyout>(card.ContextFlyout), card);

        var threeDot = card.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("channelMenu"));
        AssertRefreshMenuItem(Assert.IsAssignableFrom<MenuFlyout>(threeDot.Flyout), threeDot);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var row = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow"));
        AssertRefreshMenuItem(Assert.IsAssignableFrom<MenuFlyout>(row.ContextFlyout), row);
    }

    private static void AssertRefreshMenuItem(MenuFlyout menu, Control owner)
    {
        menu.ShowAt(owner);
        Dispatcher.UIThread.RunJobs();

        try
        {
            var refresh = menu.Items
                .OfType<MenuItem>()
                .Single(item => Equals(item.Header, "Refresh metadata"));
            Assert.NotNull(refresh.Command);
        }
        finally
        {
            menu.Hide();
        }
    }

    [AvaloniaFact]
    public async Task The_channel_context_menu_is_wired_to_the_shell_commands()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);

        var manager = services.GetRequiredService<ChannelManager>();
        var created = await manager.CreateAsync(
            new ChannelDraft { Name = "Alpha", Url = "https://www.youtube.com/@alpha" },
            TestContext.Current.CancellationToken);
        Assert.True(created.IsSuccess);
        Dispatcher.UIThread.RunJobs();

        var border = window.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(control => control.ContextFlyout is not null);
        Assert.NotNull(border);

        var menu = Assert.IsAssignableFrom<MenuFlyout>(border!.ContextFlyout);
        menu.ShowAt(border);
        Dispatcher.UIThread.RunJobs();

        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(9, items.Count(item => item.Command is not null));

        var open = items.Single(item => Equals(item.Header, "Open on YouTube"));
        Assert.True(open.Command!.CanExecute(null));

        var moveUp = items.Single(item => Equals(item.Header, "Move up"));
        var moveDown = items.Single(item => Equals(item.Header, "Move down"));
        Assert.NotNull(moveUp.Command);
        Assert.NotNull(moveDown.Command);

        var refresh = items.Single(item => Equals(item.Header, "Refresh metadata"));
        Assert.NotNull(refresh.Command);
        Assert.True(refresh.IsEnabled);

        menu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void Cards_and_rows_and_menu_buttons_use_one_shared_menu_definition()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", favorite: true),
            TestData.CreateChannel("Beta"));

        var window = shell.Window;
        var cards = window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToList();
        Assert.Equal(2, cards.Count);

        foreach (var card in cards)
        {
            Assert.IsType<ChannelActionsMenu>(card.ContextFlyout);
        }

        var first = Assert.IsType<ChannelActionsMenu>(cards[0].ContextFlyout);
        var second = Assert.IsType<ChannelActionsMenu>(cards[1].ContextFlyout);
        Assert.NotSame(first, second);
        Assert.Equal(MenuHeaders(first), MenuHeaders(second));

        var buttons = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("channelMenu"))
            .ToList();
        Assert.Equal(2, buttons.Count);
        foreach (var button in buttons)
        {
            Assert.IsType<ChannelActionsMenu>(button.Flyout);
            Assert.Equal(MenuHeaders(first), MenuHeaders(Assert.IsAssignableFrom<MenuFlyout>(button.Flyout)));
        }

        var favoriteCard = cards.Single(card =>
            ((ChannelViewModel)card.DataContext!).IsFavorite);
        var favoriteMenu = Assert.IsAssignableFrom<MenuFlyout>(favoriteCard.ContextFlyout);
        favoriteMenu.ShowAt(favoriteCard);
        Dispatcher.UIThread.RunJobs();

        var favoriteItem = favoriteMenu.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, "Remove from favorites"));
        Assert.NotNull(favoriteItem.Command);

        favoriteMenu.Hide();
    }

    [AvaloniaFact]
    public void Clicking_the_menu_button_does_not_select_the_channel()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"));

        var button = shell.Window.GetVisualDescendants()
            .OfType<Button>()
            .First(control => control.Classes.Contains("channelMenu"));
        Assert.Null(shell.ViewModel.SelectedChannel);

        var point = button.TranslatePoint(
            new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
            shell.Window);
        Assert.NotNull(point);

        shell.Window.MouseDown(point!.Value, MouseButton.Left);
        shell.Window.MouseUp(point.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(shell.ViewModel.SelectedChannel);
        (button.Flyout as MenuFlyout)?.Hide();
    }

    [AvaloniaFact]
    public async Task Toggling_favorite_updates_the_card_indicator_and_menu_label_immediately()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);

        var manager = services.GetRequiredService<ChannelManager>();
        var created = await manager.CreateAsync(
            new ChannelDraft { Name = "Alpha", Url = "https://www.youtube.com/@alpha" },
            TestContext.Current.CancellationToken);
        Assert.True(created.IsSuccess);
        Dispatcher.UIThread.RunJobs();

        var card = window.GetVisualDescendants()
            .OfType<Border>()
            .First(control => control.Classes.Contains("channelCard"));
        var star = card.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("favoriteStar"));
        Assert.True(star.IsVisible);
        var filled = star.GetVisualDescendants()
            .OfType<Avalonia.Controls.Shapes.Path>()
            .Single(path => path.Stroke is null);
        var outline = star.GetVisualDescendants()
            .OfType<Avalonia.Controls.Shapes.Path>()
            .Single(path => path.Stroke is not null);
        Assert.False(filled.IsVisible);
        Assert.True(outline.IsVisible);
        Assert.Equal("Add to favorites", ToolTip.GetTip(star));

        var menu = Assert.IsAssignableFrom<MenuFlyout>(card.ContextFlyout);
        menu.ShowAt(card);
        Dispatcher.UIThread.RunJobs();

        var favorite = menu.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, "Add to favorites"));
        Assert.NotNull(favorite.Command);
        favorite.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var updatedCard = window.GetVisualDescendants()
            .OfType<Border>()
            .First(control => control.Classes.Contains("channelCard"));
        var updatedStar = updatedCard.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("favoriteStar"));
        var updatedFilled = updatedStar.GetVisualDescendants()
            .OfType<Avalonia.Controls.Shapes.Path>()
            .Single(path => path.Stroke is null);
        var updatedOutline = updatedStar.GetVisualDescendants()
            .OfType<Avalonia.Controls.Shapes.Path>()
            .Single(path => path.Stroke is not null);
        Assert.True(updatedFilled.IsVisible);
        Assert.False(updatedOutline.IsVisible);
        Assert.Equal("Remove from favorites", ToolTip.GetTip(updatedStar));

        var updatedMenu = Assert.IsAssignableFrom<MenuFlyout>(updatedCard.ContextFlyout);
        updatedMenu.ShowAt(updatedCard);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(
            updatedMenu.Items.OfType<MenuItem>(),
            item => Equals(item.Header, "Remove from favorites"));

        updatedMenu.Hide();
        window.Close();
    }

    [AvaloniaFact]
    public void Double_clicking_a_card_opens_the_channel_in_the_default_browser()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(TestData.CreateChannel("Alpha")),
            localization: localization);
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());

        var window = new RecordingMainWindow(viewModel, settings);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var card = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        var point = card.TranslatePoint(
            new Point(card.Bounds.Width / 2, card.Bounds.Height / 2),
            window);
        Assert.NotNull(point);

        window.MouseDown(point!.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(window.Launched);
        Assert.StartsWith("https://www.youtube.com/", window.Launched[0].AbsoluteUri);

        window.Close();
        viewModel.Dispose();
    }

    [AvaloniaFact]
    public void The_visible_open_button_opens_the_channel_with_one_click()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(TestData.CreateChannel("Alpha")),
            localization: localization);
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());

        var window = new RecordingMainWindow(viewModel, settings);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var button = window.GetVisualDescendants()
            .OfType<Button>()
            .First(control => control.Classes.Contains("channelOpen"));
        var point = button.TranslatePoint(
            new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
            window);
        Assert.NotNull(point);

        window.MouseDown(point!.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(window.Launched);

        window.Close();
        viewModel.Dispose();
    }

    [AvaloniaFact]
    public void Search_box_filters_the_shared_collection_and_the_clear_button_restores_it()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", description: "Space telescope"),
            TestData.CreateChannel("Beta"));

        var window = shell.Window;
        var search = window.FindControl<ClearableSearchBox>("ChannelSearchBox");
        var emptyState = window.FindControl<StackPanel>("EmptyState");
        var clearFromEmpty = window.FindControl<Button>("ClearSearchEmptyButton");
        Assert.NotNull(search);
        Assert.NotNull(emptyState);
        Assert.NotNull(clearFromEmpty);
        var clear = search!.ClearButtonControl;

        Assert.False(clear.IsVisible);
        Assert.False(emptyState!.IsVisible);

        search.Text = "telescope";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            new[] { "Alpha" },
            shell.ViewModel.VisibleChannels.Select(channel => channel.DisplayName));
        Assert.True(clear.IsVisible);

        search.Text = "quantum";
        Dispatcher.UIThread.RunJobs();

        Assert.True(shell.ViewModel.IsEmpty);
        Assert.True(emptyState.IsVisible);
        Assert.True(clearFromEmpty!.IsVisible);
        Assert.Equal("No channels match", shell.ViewModel.EmptyTitle);

        clearFromEmpty.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, shell.ViewModel.VisibleChannels.Count);
        Assert.False(shell.ViewModel.IsEmpty);
        Assert.False(clearFromEmpty.IsVisible);
        Assert.False(clear.IsVisible);
    }

    [AvaloniaFact]
    public void Clear_button_appears_only_with_text_and_returns_focus_to_the_field()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"));

        var search = shell.Window.FindControl<ClearableSearchBox>("ChannelSearchBox");
        Assert.NotNull(search);
        var clear = search!.ClearButtonControl;

        Assert.False(clear.IsVisible);
        Assert.Equal("Clear search", AutomationProperties.GetName(clear));

        search.Input.Focus();
        search.Text = "alpha";
        Dispatcher.UIThread.RunJobs();

        Assert.True(search.HasText);
        Assert.True(clear.IsVisible);

        Assert.True(clear.Focus());
        clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.False(search.HasText);
        Assert.False(clear.IsVisible);
        Assert.Equal(string.Empty, shell.ViewModel.SearchText);
        Assert.True(search.Input.IsFocused);
    }

    [AvaloniaFact]
    public void The_clear_icon_is_filled_and_high_contrast_in_both_themes_and_every_state()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"));

        var search = shell.Window.FindControl<ClearableSearchBox>("ChannelSearchBox");
        Assert.NotNull(search);
        search!.Text = "alpha";
        Dispatcher.UIThread.RunJobs();

        var clear = search.ClearButtonControl;
        var icon = clear.GetVisualDescendants().OfType<PathIcon>().Single();

        // PathIcon fills its geometry; an open line-only path has no area and renders nothing.
        Assert.NotNull(icon.Data);
        Assert.True(
            icon.Data!.FillContains(new Point(6, 6)),
            "The clear X must be a closed, filled glyph, not an unfilled line.");
        Assert.True(icon.Bounds.Width >= 9, "The glyph is too small to see.");
        Assert.True(icon.Bounds.Height >= 9, "The glyph is too small to see.");

        var application = Application.Current!;
        var pseudo = (IPseudoClasses)clear.Classes;
        try
        {
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                application.RequestedThemeVariant = variant;
                Dispatcher.UIThread.RunJobs();
                AssertCloseIconContrast(icon, variant, "default", "TextTertiaryColor");

                pseudo.Set(":pointerover", true);
                Dispatcher.UIThread.RunJobs();
                AssertCloseIconContrast(icon, variant, "hover", "TextPrimaryColor");
                pseudo.Set(":pointerover", false);

                clear.Focus();
                Dispatcher.UIThread.RunJobs();
                AssertCloseIconContrast(icon, variant, "focus", "TextPrimaryColor");

                clear.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();
                AssertCloseIconContrast(icon, variant, "disabled", "TextTertiaryColor");
                clear.IsEnabled = true;
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AssertCloseIconContrast(
        PathIcon icon,
        ThemeVariant variant,
        string state,
        string expectedToken)
    {
        var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground);
        Assert.True(foreground.Color.A > 0, "The close glyph must be opaque.");
        Assert.True(icon.IsEffectivelyVisible, "The close glyph must remain visible.");

        Assert.True(
            Application.Current!.TryGetResource(expectedToken, variant, out var expectedValue),
            $"Missing {expectedToken} for {variant}.");
        var expected = expectedValue switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => throw new Xunit.Sdk.XunitException(
                $"{expectedToken} is not a color: {expectedValue?.GetType().Name}."),
        };
        Assert.True(
            expected == foreground.Color,
            $"{state} on {variant}: expected {expected}, got {foreground.Color}.");

        Assert.True(
            Application.Current.TryGetResource("SurfaceColor", variant, out var surfaceValue),
            $"Missing SurfaceColor for {variant}.");
        var surface = surfaceValue switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => throw new Xunit.Sdk.XunitException(
                $"SurfaceColor is not a color: {surfaceValue?.GetType().Name}."),
        };
        var ratio = AccentPalette.ContrastRatio(foreground.Color, surface);
        Assert.True(
            ratio >= 4.5,
            $"{variant} close icon in {state} state: {foreground.Color} on {surface} " +
            $"is {ratio:0.00}:1, expected at least 4.5:1.");
    }

    [AvaloniaFact]
    public void List_rows_place_the_favorite_star_next_to_the_action_icons()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", handle: "@alpha"));

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var row = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow"));
        var grid = row.GetVisualDescendants()
            .OfType<Grid>()
            .First(candidate => candidate.ColumnDefinitions.Count == 7);

        var handle = grid.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(text => text.Text == "@alpha");
        var favorite = grid.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("favoriteStar"));
        var grip = grid.GetVisualDescendants()
            .OfType<PathIcon>()
            .Single(icon => icon.Classes.Contains("reorderGrip"));
        var open = grid.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("channelOpen"));
        var menu = grid.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Classes.Contains("channelMenu"));

        var gripPanel = Assert.IsType<Panel>(grip.Parent);

        // Channel ID (handle) → Favorite star → drag grip → open → channel actions.
        Assert.Equal(2, Grid.GetColumn(handle));
        Assert.Equal(3, Grid.GetColumn(favorite));
        Assert.Equal(4, Grid.GetColumn(gripPanel));
        Assert.Equal(5, Grid.GetColumn(open));
        Assert.Equal(6, Grid.GetColumn(menu));
    }

    [AvaloniaFact]
    public void The_sort_menu_is_localized_and_each_item_runs_its_order()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));

        var window = shell.Window;
        var button = window.FindControl<Button>("SortButton");
        Assert.NotNull(button);

        var menu = Assert.IsAssignableFrom<MenuFlyout>(button!.Flyout);
        menu.ShowAt(button);
        Dispatcher.UIThread.RunJobs();

        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(
            new[]
            {
                "Personalized",
                "Name A–Z",
                "Name Z–A",
                "Handle A–Z",
                "Handle Z–A",
                "Newest first",
                "Oldest first",
                "Category",
            },
            items.Select(item => item.Header?.ToString()));

        var descending = items.Single(item => Equals(item.Header, "Name Z–A"));
        descending.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ChannelSortOption.NameDescending, shell.ViewModel.SortOption);
        Assert.Equal("Name Z–A", shell.ViewModel.SortLabel);
        Assert.Equal(
            new[] { "Beta", "Alpha" },
            shell.ViewModel.VisibleChannels.Select(channel => channel.DisplayName));

        shell.Localization.SetLanguage("fr");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Nom Z–A", shell.ViewModel.SortLabel);

        menu.Hide();
    }

    [AvaloniaFact]
    public void The_category_sort_item_is_hidden_inside_a_single_category()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId),
            TestData.CreateChannel("Beta", BuiltInCategories.GamingId));

        var window = shell.Window;
        var button = window.FindControl<Button>("SortButton");
        Assert.NotNull(button);
        var menu = Assert.IsAssignableFrom<MenuFlyout>(button!.Flyout);

        menu.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        Assert.True(menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Category")).IsVisible);
        menu.Hide();

        shell.ViewModel.Categories
            .Single(item => item.CategoryId == BuiltInCategories.ScienceId)
            .SelectCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        menu.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        Assert.False(menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Category")).IsVisible);
        menu.Hide();

        shell.ViewModel.PrimaryNavigation[0].SelectCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        menu.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
        Assert.True(menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Category")).IsVisible);
        menu.Hide();
    }

    [AvaloniaFact]
    public void Category_sort_renders_section_headers_in_the_grid_and_the_list()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Gamma", BuiltInCategories.GamingId, sortOrder: 0),
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, sortOrder: 1),
            TestData.CreateChannel("Delta", categoryId: null, sortOrder: 2));

        var window = shell.Window;
        shell.ViewModel.SortByCategoryCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var grid = window.FindControl<ItemsControl>("GridItems");
        Assert.NotNull(grid);
        Assert.Equal(
            new[] { "Gaming", "Science", "Uncategorized" },
            SectionHeaders(grid!));
        Assert.Equal(3, shell.ViewModel.VisibleGroups.Count);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var list = window.FindControl<ItemsControl>("ListItems");
        Assert.NotNull(list);
        Assert.Equal(
            new[] { "Gaming", "Science", "Uncategorized" },
            SectionHeaders(list!));

        shell.ViewModel.SortPersonalizedCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(SectionHeaders(grid));
    }

    private static string[] SectionHeaders(ItemsControl items) =>
        items.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(text => text.Classes.Contains("eyebrow") && text.IsVisible)
            .Select(text => text.Text ?? string.Empty)
            .ToArray();

    private static string[] MenuHeaders(MenuFlyout menu) =>
        menu.Items.OfType<MenuItem>().Select(item => item.Header?.ToString() ?? string.Empty).ToArray();

    private sealed class RecordingMainWindow : MainWindow
    {
        public RecordingMainWindow(MainWindowViewModel viewModel, SettingsViewModel settings)
            : base(viewModel, settings)
        {
        }

        public List<Uri> Launched { get; } = new();

        protected override Task LaunchChannelUriAsync(Uri uri)
        {
            Launched.Add(uri);
            return Task.CompletedTask;
        }
    }

    [AvaloniaFact]
    public void Development_sample_data_is_tracked_by_the_view_model()
    {
        using var seeded = new ShellHost(isDevelopmentSeed: true, TestData.CreateChannel("Alpha"));
        Assert.True(seeded.ViewModel.IsDevelopmentSeed);
        Assert.NotNull(seeded.ViewModel.VisibleChannels);
        Assert.Equal(
            0,
            seeded.Window.GetVisualDescendants()
                .OfType<Border>()
                .Count(border => border.Name == "SampleDataBadge"));

        using var production = new ShellHost(isDevelopmentSeed: false, TestData.CreateChannel("Alpha"));
        Assert.False(production.ViewModel.IsDevelopmentSeed);
        Assert.NotNull(production.ViewModel.VisibleChannels);
    }

    [AvaloniaFact]
    public void Empty_library_shows_the_empty_state_instead_of_the_library()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false);

        var emptyState = shell.Window.FindControl<StackPanel>("EmptyState");
        var gridScroll = shell.Window.FindControl<ScrollViewer>("GridScroll");
        var listScroll = shell.Window.FindControl<ScrollViewer>("ListScroll");
        Assert.NotNull(emptyState);
        Assert.NotNull(gridScroll);
        Assert.NotNull(listScroll);
        Assert.True(emptyState!.IsVisible);
        Assert.False(gridScroll!.IsVisible);
        Assert.False(listScroll!.IsVisible);
    }

    [AvaloniaFact]
    public void Settings_accent_swatches_apply_the_choice_to_the_live_application()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var accent = new AccentService(new AvaloniaAccentApplier());
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            accent,
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
        var application = Application.Current!;
        var dialog = new SettingsDialog(settings);

        try
        {
            application.RequestedThemeVariant = ThemeVariant.Light;
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var swatches = dialog.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Classes.Contains("accentSwatch"))
                .ToArray();

            Assert.Equal(settings.AccentPresets.Count, swatches.Length);

            var blue = swatches.Single(button =>
                button.DataContext is AccentOption option && option.Hex == "#2563EB");
            Assert.NotNull(blue.Command);
            blue.Command!.Execute(blue.CommandParameter);
            Dispatcher.UIThread.RunJobs();

            Assert.True(application.TryGetResource("AccentBrush", ThemeVariant.Light, out var brush));
            Assert.Equal(Color.Parse("#2563EB"), Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color);
        }
        finally
        {
            dialog.Close();
            accent.Apply(null);
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void French_accent_settings_stay_inside_the_dialog_card()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("fr");
        LocalizationHost.Initialize(localization);
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
        var dialog = new SettingsDialog(settings);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var card = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("card"));
            var swatches = dialog.GetVisualDescendants()
                .OfType<ItemsControl>()
                .Single(control => ReferenceEquals(control.ItemsSource, settings.AccentPresets));
            var row = Assert.IsType<WrapPanel>(swatches.Parent);
            var reset = Assert.IsType<Button>(row.Children[^1]);

            Assert.Equal("Rétablir par défaut", Assert.IsType<string>(reset.Content));

            // The row wraps when the reset label is long, so every control must stay inside the
            // card's content box (card width minus its 24 px padding).
            var contentRight = card.Bounds.Width - 24 + 0.5;
            foreach (var control in new Control[] { swatches, reset })
            {
                var right = control.TranslatePoint(new Point(control.Bounds.Width, 0), card);
                Assert.NotNull(right);
                Assert.True(
                    right!.Value.X <= contentRight,
                    $"{control.GetType().Name} overflows the card by {right.Value.X - contentRight:0.0} px " +
                    $"(card {card.Bounds.Width:0.0}, control {control.Bounds.Width:0.0}).");
            }
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void A_custom_accent_shows_a_filled_indicator_in_the_settings_dialog()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var accent = new AccentService(new AvaloniaAccentApplier());
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            accent,
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
        var dialog = new SettingsDialog(settings);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var indicator = dialog.FindControl<Border>("CustomAccentIndicator");
            Assert.NotNull(indicator);
            Assert.False(indicator!.IsVisible);

            accent.Apply("#112233");
            Dispatcher.UIThread.RunJobs();

            Assert.True(settings.IsCustomAccentSelected);
            Assert.True(indicator.IsVisible);
            Assert.All(settings.AccentPresets, option => Assert.False(option.IsSelected));

            accent.Apply("#2563EB");
            Dispatcher.UIThread.RunJobs();

            Assert.False(settings.IsCustomAccentSelected);
            Assert.False(indicator.IsVisible);
        }
        finally
        {
            dialog.Close();
            accent.Apply(null);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Theme_selector_applies_the_variant_to_the_application()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var settings = services.GetRequiredService<SettingsViewModel>();

        settings.SelectedTheme = settings.Themes.Single(option => option.Theme == AppTheme.Dark);
        Assert.Same(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);

        settings.SelectedTheme = settings.Themes.Single(option => option.Theme == AppTheme.Light);
        Assert.Same(ThemeVariant.Light, Application.Current.RequestedThemeVariant);

        settings.SelectedTheme = settings.Themes.Single(option => option.Theme == AppTheme.System);
        Assert.Same(ThemeVariant.Default, Application.Current.RequestedThemeVariant);
    }

    [AvaloniaFact]
    public void Theme_brushes_resolve_for_both_variants()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var application = Application.Current!;

        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            application.RequestedThemeVariant = variant;

            Assert.True(application.TryGetResource("SurfaceBrush", variant, out var surface));
            Assert.NotNull(surface);
            Assert.True(application.TryGetResource("TextPrimaryBrush", variant, out var text));
            Assert.NotNull(text);
        }

        application.RequestedThemeVariant = ThemeVariant.Default;
    }

    [AvaloniaFact]
    public void Window_opens_with_the_expected_minimum_size()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = services.GetRequiredService<MainWindow>();

        Assert.InRange(window.MinWidth, 900, 1000);
        Assert.True(window.MinHeight >= 560);
    }

    [AvaloniaFact]
    public void The_add_category_button_is_enabled_and_starts_the_request()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);
        var viewModel = services.GetRequiredService<MainWindowViewModel>();

        var button = window.FindControl<Button>("AddCategoryButton");
        Assert.NotNull(button);
        Assert.True(button!.IsEnabled);
        Assert.Same(viewModel.AddCategoryCommand, button.Command);
        Assert.Equal("Create a new category.", ToolTip.GetTip(button));

        var requested = 0;
        viewModel.AddCategoryRequested += (_, _) => requested++;
        button.Command!.Execute(button.CommandParameter);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, requested);

        window.Close();
    }

    [AvaloniaFact]
    public void A_custom_category_appears_in_the_sidebar_with_edit_and_reorder_affordances()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);
        var manager = services.GetRequiredService<CategoryManager>();

        var created = manager.Create(new CategoryDraft
        {
            BaseName = "Photography",
            Icon = "tag",
            Color = "#112233",
        });
        Assert.True(created.IsValid);
        Dispatcher.UIThread.RunJobs();

        var categories = window.FindControl<ItemsControl>("CategoriesItems");
        Assert.NotNull(categories);

        var items = categories!.ItemsSource!.Cast<NavigationItemViewModel>().ToArray();
        var custom = items.Single(item => item.DisplayName == "Photography");
        Assert.True(custom.CanEdit);
        Assert.True(custom.CanDelete);
        Assert.True(custom.CanReorder);
        Assert.False(custom.IsBuiltIn);
        Assert.Equal("tag", custom.IconKey);
        Assert.NotNull(custom.ColorBrush);
        Assert.NotNull(custom.EditCommand);
        Assert.Null(items[^1].CategoryId);
        Assert.False(items[^1].CanReorder);

        window.Close();
    }

    [AvaloniaFact]
    public void Sidebar_shows_the_version_under_the_brand_without_a_logo_and_not_in_the_footer()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false);

        var brand = shell.Window.FindControl<StackPanel>("SidebarBrand");
        var version = shell.Window.FindControl<TextBlock>("SidebarVersion");
        var footer = shell.Window.FindControl<Border>("SidebarFooter");
        Assert.NotNull(brand);
        Assert.NotNull(version);
        Assert.NotNull(footer);

        // One source of truth: the sidebar reads the assembly version through AppInfo.
        Assert.Equal("v" + AppInfo.Version, AppInfo.DisplayVersion);
        Assert.Equal(AppInfo.DisplayVersion, version!.Text);

        // The logo stays the window and executable icon; it is not repeated in the sidebar.
        Assert.Empty(brand!.GetVisualDescendants().OfType<Image>());

        // The version appears exactly once, under the brand, not in the pinned footer.
        var footerTexts = footer!.GetVisualDescendants()
            .OfType<TextBlock>()
            .Select(text => text.Text)
            .ToArray();
        Assert.DoesNotContain(AppInfo.Version, footerTexts);
        Assert.DoesNotContain(AppInfo.DisplayVersion, footerTexts);
        Assert.DoesNotContain("Version", footerTexts);
    }

    [AvaloniaFact]
    public void Library_actions_fit_one_row_inside_the_settings_card_in_both_languages()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
        var dialog = new SettingsDialog(settings);

        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();

            var card = dialog.GetVisualDescendants()
                .OfType<Border>()
                .Single(border => border.Classes.Contains("card"));
            var contentRight = card.Bounds.Width - 24 + 0.5;

            foreach (var language in new[] { "en", "fr" })
            {
                localization.SetLanguage(language);
                Dispatcher.UIThread.RunJobs();

                var panel = dialog.FindControl<WrapPanel>("LibraryButtons");
                var export = dialog.FindControl<Button>("ExportLibraryButton");
                var import = dialog.FindControl<Button>("ImportLibraryButton");
                var backups = dialog.FindControl<Button>("OpenBackupsButton");
                Assert.NotNull(panel);
                Assert.NotNull(export);
                Assert.NotNull(import);
                Assert.NotNull(backups);

                var buttons = new[] { export!, import!, backups! };
                Assert.All(buttons, button =>
                    Assert.True(button.Bounds.Width > 0 && button.Bounds.Height > 0));

                // WrapPanel puts every button on one row while the short labels fit.
                var tops = buttons
                    .Select(button => button.TranslatePoint(new Point(0, 0), panel)!.Value.Y)
                    .ToArray();
                Assert.True(
                    tops.All(top => Math.Abs(top - tops[0]) <= 0.5),
                    $"{language}: panel {panel.Bounds.Width:0.0} (desired {panel.DesiredSize.Width:0.0}), " +
                    $"card {card.Bounds.Width:0.0}; " +
                    $"widths {string.Join(", ", buttons.Select(button => $"{button.Bounds.Width:0.0}/{button.DesiredSize.Width:0.0}"))}; " +
                    $"content {string.Join(" | ", buttons.Select(button => button.Content))}; " +
                    $"tops {string.Join(", ", tops.Select(top => top.ToString("0.0")))}.");

                foreach (var button in buttons)
                {
                    var origin = button.TranslatePoint(new Point(0, 0), card);
                    var right = button.TranslatePoint(new Point(button.Bounds.Width, 0), card);
                    Assert.NotNull(origin);
                    Assert.NotNull(right);
                    Assert.True(
                        origin!.Value.X >= 24 - 0.5,
                        $"{button.Name} starts left of the card padding in {language}.");
                    Assert.True(
                        right!.Value.X <= contentRight,
                        $"{button.Name} overflows the card by {right.Value.X - contentRight:0.0} px in {language}.");
                }

                Assert.Equal(localization.Get("Settings.Library.ExportShort"), export!.Content);
                Assert.Equal(localization.Get("Settings.Library.ImportShort"), import!.Content);
                Assert.Equal(localization.Get("Settings.Library.Export"), ToolTip.GetTip(export));
                Assert.Equal(localization.Get("Settings.Library.Import"), ToolTip.GetTip(import));
                Assert.Equal(localization.Get("Settings.Library.Export"), AutomationProperties.GetName(export));
                Assert.Equal(localization.Get("Settings.Library.Import"), AutomationProperties.GetName(import));
            }
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task An_import_with_appearance_keeps_the_main_window_alive_and_shows_the_report()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);
        var viewModel = services.GetRequiredService<MainWindowViewModel>();
        var transfer = services.GetRequiredService<LibraryTransferService>();
        var localization = services.GetRequiredService<ILocalizationService>();
        var application = Application.Current!;

        var path = Path.Combine(temp.Path, "import.zip");
        LibraryArchiveTestSupport.WriteArchive(
            path,
            new[] { LibraryArchiveTestSupport.Channel("Imported", sortOrder: 0) },
            settings: new LibraryArchiveSettingsDocument
            {
                Theme = nameof(AppTheme.Dark),
                AccentColor = "#112233",
                DefaultView = nameof(LibraryViewMode.List),
                CardSize = nameof(CardSize.Large),
                SortOption = nameof(ChannelSortOption.NameAscending),
            });

        try
        {
            using var package = await transfer.ReadAsync(
                path,
                cancellationToken: TestContext.Current.CancellationToken);
            var plan = transfer.Plan(
                package,
                new LibraryImportOptions(
                    LibraryImportMode.Merge,
                    LibraryDuplicateStrategy.KeepExisting,
                    ImportAppearance: true));
            var report = await transfer.ApplyAsync(
                package,
                plan,
                cancellationToken: TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            // The window must survive the import and show the imported channel immediately.
            Assert.True(window.IsVisible);
            Assert.Equal(1, report.ImportedChannels);
            Assert.Contains(viewModel.VisibleChannels, channel => channel.DisplayName == "Imported");
            Assert.Contains(
                window.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("channelCard"));
            Assert.Same(ThemeVariant.Dark, application.RequestedThemeVariant);

            // The report renders from the real report view model used by the dialog.
            var reportDialog = new ImportReportDialog(new ImportReportViewModel(localization, report));
            try
            {
                reportDialog.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.True(reportDialog.IsVisible);
                Assert.IsType<ImportReportViewModel>(reportDialog.DataContext);
                Assert.Contains(
                    reportDialog.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.Text == "1");
            }
            finally
            {
                reportDialog.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Category_sort_menu_checks_the_current_choice_and_applies_a_click()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false);

        var button = shell.Window.FindControl<Button>("CategorySortButton");
        Assert.NotNull(button);
        Assert.True(button!.Focusable);

        var flyout = Assert.IsType<MenuFlyout>(button.Flyout);
        var items = flyout.Items.Cast<MenuItem>().ToList();
        Assert.Equal(3, items.Count);

        flyout.ShowAt(button);
        Dispatcher.UIThread.RunJobs();

        try
        {
            Assert.True(items[0].IsChecked);
            Assert.False(items[1].IsChecked);
            Assert.False(items[2].IsChecked);

            items[1].Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(CategorySortOption.NameAscending, shell.ViewModel.CategorySort);
            Assert.False(items[0].IsChecked);
            Assert.True(items[1].IsChecked);
            Assert.False(items[2].IsChecked);
        }
        finally
        {
            flyout.Hide();
            Dispatcher.UIThread.RunJobs();
        }
    }
}

