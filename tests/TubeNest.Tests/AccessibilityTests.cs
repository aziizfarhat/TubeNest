using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Notifications;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Screen-reader and non-color accessibility guarantees. The visual-tree audit walks the real
/// headless controls, so a new icon-only button without an accessible name fails the build.
/// </summary>
public class AccessibilityTests
{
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
            Settings = new SettingsViewModel(
                Localization,
                new ThemeService(new RecordingThemeApplier()),
                TestData.CreateAccent(),
                new RecordingSettingsService(),
                new InMemorySecretsStore(),
                new FakeYouTubeService());
            Window = new MainWindow(ViewModel, Settings);
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public MainWindow Window { get; }

        public MainWindowViewModel ViewModel { get; }

        public SettingsViewModel Settings { get; }

        public LocalizationService Localization { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
        }
    }

    private static SettingsViewModel CreateSettings(LocalizationService localization) =>
        new(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());

    private static ChannelEditorViewModel CreateChannelEditor(LocalizationService localization) =>
        new(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));

    private static void AssertEveryIconOnlyControlIsNamed(Window window)
    {
        var offenders = new List<string>();

        foreach (var button in window.GetVisualDescendants().OfType<Button>())
        {
            if (!button.IsEffectivelyVisible || HasVisibleText(button))
            {
                continue;
            }

            var name = AutomationProperties.GetName(button);
            if (string.IsNullOrWhiteSpace(name))
            {
                offenders.Add($"{button.Name ?? button.Classes.FirstOrDefault() ?? button.GetType().Name} " +
                              $"({button.Bounds.Width:0}x{button.Bounds.Height:0})");
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"{window.GetType().Name}: icon-only controls without AutomationProperties.Name: " +
            string.Join(", ", offenders));
    }

    private static bool HasVisibleText(Control control) =>
        control.GetVisualDescendants()
            .OfType<TextBlock>()
            .Any(text => text.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(text.Text));

    private static void ScanDialog(Window dialog)
    {
        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();
            AssertEveryIconOnlyControlIsNamed(dialog);
        }
        finally
        {
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Every_icon_only_control_has_an_accessible_name_in_the_shell_and_dialogs()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, favorite: true),
            TestData.CreateChannel("Beta"));
        var window = shell.Window;

        AssertEveryIconOnlyControlIsNamed(window);

        shell.ViewModel.SearchText = "Alpha";
        Dispatcher.UIThread.RunJobs();
        AssertEveryIconOnlyControlIsNamed(window);
        shell.ViewModel.SearchText = string.Empty;
        Dispatcher.UIThread.RunJobs();

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        AssertEveryIconOnlyControlIsNamed(window);

        var localization = shell.Localization;
        var catalog = TestData.CreateCatalog();
        var custom = new Category
        {
            Id = "custom-photography",
            BaseName = "Photography",
            Icon = "tag",
            Color = "#112233",
        };
        catalog.Add(custom);

        ScanDialog(new SettingsDialog(CreateSettings(localization)));
        ScanDialog(new ChannelEditorDialog(CreateChannelEditor(localization)));
        ScanDialog(new CategoryEditorDialog(new CategoryEditorViewModel(
            localization,
            existing: null,
            _ => CategoryValidationResult.Success)));
        ScanDialog(new ChannelDeleteDialog(new ChannelDeleteViewModel(
            localization,
            TestData.CreateChannel("Alpha"),
            () => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))));
        ScanDialog(new CategoryDeleteDialog(new CategoryDeleteViewModel(
            localization,
            custom,
            channelCount: 0,
            catalog.Categories,
            _ => CategoryValidationResult.Success)));
        ScanDialog(new AboutWindow(new AboutViewModel(new PersistencePaths(
            Path.Combine(Path.GetTempPath(), "TubeNest.Tests", Guid.NewGuid().ToString("N"))))));
    }

    [AvaloniaFact]
    public void Channel_cards_and_rows_expose_name_category_and_favorite_state()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Deep Field", BuiltInCategories.ScienceId, favorite: true));

        var card = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        var cardName = AutomationProperties.GetName(card);
        Assert.Contains("Deep Field", cardName);
        Assert.Contains("Science", cardName);
        Assert.Contains("favorite", cardName, StringComparison.OrdinalIgnoreCase);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var row = shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow"));
        var rowName = AutomationProperties.GetName(row);
        Assert.Contains("Deep Field", rowName);
        Assert.Contains("Science", rowName);
        Assert.Contains("favorite", rowName, StringComparison.OrdinalIgnoreCase);

        shell.Localization.SetLanguage("fr");
        Dispatcher.UIThread.RunJobs();

        var localized = AutomationProperties.GetName(shell.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelRow")));
        Assert.Contains("Deep Field", localized);
        Assert.Contains("Science", localized);
        Assert.Contains("favori", localized, StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public void Category_navigation_names_include_the_live_channel_count()
    {
        using var shell = new ShellHost(
            isDevelopmentSeed: false,
            TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId),
            TestData.CreateChannel("Beta", BuiltInCategories.ScienceId));

        var button = CategoryButton(shell.Window, "Science");
        var name = AutomationProperties.GetName(button);
        Assert.Contains("Science", name);
        Assert.Contains("2", name);
        Assert.Contains("channels", name, StringComparison.OrdinalIgnoreCase);

        shell.Localization.SetLanguage("fr");
        Dispatcher.UIThread.RunJobs();

        var localized = AutomationProperties.GetName(CategoryButton(shell.Window, "Science"));
        Assert.Contains("Science", localized);
        Assert.Contains("2", localized);
    }

    private static Button CategoryButton(Window window, string label) =>
        window.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Classes.Contains("nav") &&
                             button.GetVisualDescendants()
                                 .OfType<TextBlock>()
                                 .Any(text => text.Text == label));

    [AvaloniaFact]
    public void The_notification_banner_is_exposed_as_a_live_region()
    {
        using var shell = new ShellHost(isDevelopmentSeed: false, TestData.CreateChannel("Alpha"));
        var banner = shell.Window.FindControl<Border>("NotificationBanner");

        Assert.NotNull(banner);
        Assert.NotEqual(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(banner!));
    }
}
