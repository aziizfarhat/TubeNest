using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using TubeNest.Services.Localization;
using TubeNest.Services.Platform;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;
namespace TubeNest.Tests;

public class WindowTitleBarThemeTests
{
    [AvaloniaFact]
    public void Applying_without_a_platform_handle_is_safe_on_every_platform()
    {
        var window = new Window();

        new NullWindowTitleBarTheme().Apply(window, dark: true);
        new WindowsWindowTitleBarTheme().Apply(window, dark: false);
    }

    [AvaloniaFact]
    public void The_main_window_syncs_the_title_bar_with_the_effective_theme()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var viewModel = TestData.CreateViewModel(localization: localization);
        var settings = new SettingsViewModel(
            localization,
            new ThemeService(new AvaloniaThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
        var recorder = new RecordingWindowTitleBarTheme();
        var window = new MainWindow(viewModel, settings, null, localization, null, null, null, recorder);

        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.NotEmpty(recorder.Applied);

            settings.SelectedTheme = settings.Themes.Single(option => option.Theme == AppTheme.Dark);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.True(recorder.Applied[^1]);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
            Avalonia.Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Default;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class RecordingWindowTitleBarTheme : IWindowTitleBarTheme
    {
        public List<bool> Applied { get; } = new();

        public void Apply(Window window, bool dark) => Applied.Add(dark);
    }
}