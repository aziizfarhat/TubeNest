using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using TubeNest.Persistence;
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

        new NullWindowChrome().Apply(window);
        new NullWindowChrome().UpdateTheme(window, dark: true);
        new WindowsWindowChrome().Apply(window);
        new WindowsWindowChrome().UpdateTheme(window, dark: false);
    }

    [AvaloniaFact]
    public void The_main_window_requests_the_themed_client_area()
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

        var recorder = new RecordingWindowChrome();
        var previous = WindowChrome.Service;
        WindowChrome.Service = recorder;

        var window = new MainWindow(viewModel, settings);

        try
        {
            Assert.True(WindowChrome.GetIsEnabled(window));

            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, recorder.ApplyCount);
            Assert.False(recorder.Applied[^1]);

            settings.SelectedTheme = settings.Themes.Single(option => option.Theme == AppTheme.Dark);
            Dispatcher.UIThread.RunJobs();

            Assert.True(recorder.Applied[^1]);
        }
        finally
        {
            WindowChrome.Service = previous;
            window.Close();
            viewModel.Dispose();
            Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void Every_modal_window_opts_into_the_shared_dialog_title_bar()
    {
        var views = Path.Combine(RepositoryRoot(), "src", "TubeNest", "Views");
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(views, "*.axaml"))
        {
            var name = Path.GetFileName(file);
            var text = File.ReadAllText(file);
            if (!text.Contains("<Window ", StringComparison.Ordinal) ||
                string.Equals(name, "MainWindow.axaml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!text.Contains("Classes=\"dialog\"", StringComparison.Ordinal))
            {
                offenders.Add(name);
            }
        }

        Assert.True(offenders.Count == 0, "Modals without the dialog chrome: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Minimize_glyph_is_a_centred_dash_in_the_caption_theme()
    {
        // The headless host does not instantiate WindowDrawnDecorations, so the real
        // PART_MinimizeButton never enters its visual tree. Check the theme contract here:
        // a 10 x 1 dash, centred by the caption button's content presenter. The centring was
        // verified against a real window with a Win32 PrintWindow capture: the dash's pixel
        // centre (y=18) matched the maximize square and close cross (y=17.5) within 0.5 px.
        // Modal dialogs hide the minimize button entirely, so only the main window shows one.
        var path = Path.Combine(
            RepositoryRoot(),
            "src",
            "TubeNest",
            "Resources",
            "Themes",
            "WindowChrome.axaml");
        var document = XDocument.Load(path);
        XNamespace ns = "https://github.com/avaloniaui";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        var captionTheme = document.Descendants(ns + "ControlTheme")
            .Single(element => (string?)element.Attribute(x + "Key") == "TubeNestCaptionButton");
        Assert.Contains(captionTheme.Elements(ns + "Setter"), setter =>
            (string?)setter.Attribute("Property") == "VerticalContentAlignment" &&
            (string?)setter.Attribute("Value") == "Center");

        var minimize = document.Descendants(ns + "Button")
            .Single(element => (string?)element.Attribute(x + "Name") == "PART_MinimizeButton");
        XNamespace controls = "using:TubeNest.Controls";
        var glyph = minimize.Elements(controls + "AppPath").Single();
        Assert.Equal("10", (string?)glyph.Attribute("Width"));
        Assert.Equal("1", (string?)glyph.Attribute("Height"));
        Assert.Equal(Services.Icons.UiIcons.Minimize, (string?)glyph.Attribute("IconKey"));
        Assert.Equal(
            "M0,0 H10 V1 H0 Z",
            Services.Icons.UiIcons.Find(Services.Icons.UiIcons.Minimize)!.PathData);
    }

    [AvaloniaFact]
    public void Modal_and_form_surfaces_are_distinct_tokens_in_both_themes()
    {
        var application = Application.Current!;

        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var windowBrush = SolidColor(application, "WindowBackgroundBrush", variant);
            var modalBrush = SolidColor(application, "ModalBackgroundBrush", variant);
            var panelBrush = SolidColor(application, "FormPanelBrush", variant);
            var inputBrush = SolidColor(application, "InputBackgroundBrush", variant);
            var titleBarBrush = SolidColor(application, "TitleBarBackgroundBrush", variant);

            Assert.NotEqual(windowBrush, modalBrush);
            Assert.NotEqual(modalBrush, panelBrush);
            Assert.NotEqual(windowBrush, panelBrush);
            Assert.NotEqual(panelBrush, inputBrush);
            Assert.NotEqual(modalBrush, titleBarBrush);
        }
    }

    [AvaloniaFact]
    public void About_uses_the_dialog_chrome_and_the_modal_background()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        using var temp = new TempDirectory();
        var window = new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path)));

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.True(WindowChrome.GetIsEnabled(window));
            Assert.NotNull(window.WindowDecorationsTheme);

            Assert.True(
                Application.Current!.TryGetResource(
                    "ModalBackgroundBrush",
                    window.ActualThemeVariant,
                    out var expected),
                "Missing ModalBackgroundBrush.");
            var background = Assert.IsAssignableFrom<ISolidColorBrush>(window.Background);
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(expected).Color, background.Color);
        }
        finally
        {
            window.Close();
        }
    }

    private static Color SolidColor(IResourceHost host, string key, ThemeVariant variant)
    {
        Assert.True(host.TryGetResource(key, variant, out var resource), $"Missing resource '{key}'.");
        return Assert.IsAssignableFrom<ISolidColorBrush>(resource).Color;
    }

    private sealed class RecordingWindowChrome : IWindowChrome
    {
        public int ApplyCount { get; private set; }

        public List<bool> Applied { get; } = new();

        public void Apply(Window window) => ApplyCount++;

        public void UpdateTheme(Window window, bool dark) => Applied.Add(dark);
    }

    private static string RepositoryRoot([CallerFilePath] string caller = "")
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(caller)!);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TubeNest.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test source path.");
    }
}
