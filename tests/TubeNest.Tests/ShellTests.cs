using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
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
                new RecordingSettingsService());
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
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));

        var grid = shell.Window.FindControl<ItemsControl>("GridItems");
        var list = shell.Window.FindControl<ItemsControl>("ListItems");

        Assert.NotNull(grid);
        Assert.NotNull(list);
        Assert.Same(shell.ViewModel.VisibleChannels, grid!.ItemsSource);
        Assert.Same(shell.ViewModel.VisibleChannels, list!.ItemsSource);
        Assert.Equal(2, shell.ViewModel.VisibleChannels.Count);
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
        Assert.Equal(19, items.Length);
        Assert.Equal("Gaming", items[0].DisplayName);
        Assert.Null(items[^1].CategoryId);
        Assert.Equal("Uncategorized", items[^1].DisplayName);

        window.Close();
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
    public void Search_stays_disabled_while_manual_channel_management_is_available()
    {
        using var temp = new TempDirectory();
        using var services = BuildServices(temp);
        var window = OpenSeededShell(services);

        var search = window.FindControl<TextBox>("SearchBox");
        var addChannel = window.FindControl<Button>("AddChannelButton");
        Assert.NotNull(search);
        Assert.NotNull(addChannel);

        Assert.False(search!.IsEnabled);
        Assert.Equal("Instant search arrives with the channel library.", ToolTip.GetTip(search));

        Assert.True(addChannel!.IsEnabled);
        Assert.Equal("Add a channel manually.", ToolTip.GetTip(addChannel));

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
            .FirstOrDefault(control => control.ContextMenu is not null);
        Assert.NotNull(border);

        var menu = border!.ContextMenu!;
        menu.Open(border);
        Dispatcher.UIThread.RunJobs();

        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal(6, items.Count(item => item.Command is not null));

        var open = items.Single(item => Equals(item.Header, "Open on YouTube"));
        Assert.True(open.Command!.CanExecute(null));

        var refresh = items.Single(item => Equals(item.Header, "Refresh metadata"));
        Assert.False(refresh.IsEnabled);
        Assert.Null(refresh.Command);

        menu.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void Development_sample_data_is_announced_in_the_header()
    {
        using var seeded = new ShellHost(isDevelopmentSeed: true, TestData.CreateChannel("Alpha"));
        var seededBadge = seeded.Window.FindControl<Border>("SampleDataBadge");
        Assert.NotNull(seededBadge);
        Assert.True(seededBadge!.IsVisible);

        using var production = new ShellHost(isDevelopmentSeed: false, TestData.CreateChannel("Alpha"));
        var productionBadge = production.Window.FindControl<Border>("SampleDataBadge");
        Assert.NotNull(productionBadge);
        Assert.False(productionBadge!.IsVisible);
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

        Assert.True(window.MinWidth >= 800);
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
        Assert.NotNull(custom.IconGeometry);
        Assert.NotNull(custom.ColorBrush);
        Assert.NotNull(custom.EditCommand);
        Assert.Null(items[^1].CategoryId);
        Assert.False(items[^1].CanReorder);

        window.Close();
    }
}
