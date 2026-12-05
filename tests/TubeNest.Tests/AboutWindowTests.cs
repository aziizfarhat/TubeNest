using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Persistence;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

public class AboutWindowTests
{
    [AvaloniaFact]
    public void About_window_shows_the_brand_and_localized_actions_and_closes_with_escape()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        using var temp = new TempDirectory();
        var viewModel = new AboutViewModel(new PersistencePaths(temp.Path));
        var window = new AboutWindow(viewModel);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, window.DataContext);
        Assert.NotNull(window.Icon);
        Assert.Contains(
            window.GetVisualDescendants().OfType<Image>(),
            image => image.Source is not null);

        Assert.Equal("GitHub repository", Assert.IsType<Button>(window.FindControl<Button>("RepositoryButton")).Content);
        Assert.Equal("Open data folder", Assert.IsType<Button>(window.FindControl<Button>("OpenDataFolderButton")).Content);
        Assert.Equal("Copy diagnostic info", Assert.IsType<Button>(window.FindControl<Button>("CopyDiagnosticsButton")).Content);
        Assert.Equal("License", Assert.IsType<Button>(window.FindControl<Button>("LicenseButton")).Content);
        Assert.Equal(
            "Free for noncommercial use. See the LICENSE file.",
            window.FindControl<TextBlock>("LicenseNoticeText")?.Text);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.IsVisible);
    }

    [AvaloniaFact]
    public void About_window_is_localized_in_french()
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("fr");
        LocalizationHost.Initialize(localization);
        using var temp = new TempDirectory();
        var window = new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path)));

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("À propos de TubeNest", window.Title);
        Assert.Equal("Dépôt GitHub", Assert.IsType<Button>(window.FindControl<Button>("RepositoryButton")).Content);
        Assert.Equal(
            "Ouvrir le dossier de données",
            Assert.IsType<Button>(window.FindControl<Button>("OpenDataFolderButton")).Content);
        Assert.Equal(
            "Copier les informations de diagnostic",
            Assert.IsType<Button>(window.FindControl<Button>("CopyDiagnosticsButton")).Content);
        Assert.Equal("Licence", Assert.IsType<Button>(window.FindControl<Button>("LicenseButton")).Content);
        Assert.Equal(
            "Utilisation gratuite à des fins non commerciales. Consultez le fichier LICENSE.",
            window.FindControl<TextBlock>("LicenseNoticeText")?.Text);

        window.Close();
    }

    [AvaloniaFact]
    public void About_actions_share_one_row_and_vertical_scrolling_is_only_a_safety_net()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        using var temp = new TempDirectory();
        var window = new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path)));
        var application = Application.Current!;

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                application.RequestedThemeVariant = variant;
                Dispatcher.UIThread.RunJobs();
                AssertAboutFits(window);
            }

            localization.SetLanguage("fr");
            Dispatcher.UIThread.RunJobs();
            AssertAboutFits(window);
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
    }

    private static void AssertAboutFits(AboutWindow window)
    {
        var buttons = new[]
        {
            window.FindControl<Button>("RepositoryButton"),
            window.FindControl<Button>("OpenDataFolderButton"),
            window.FindControl<Button>("CopyDiagnosticsButton"),
            window.FindControl<Button>("LicenseButton"),
        };
        Assert.All(buttons, button => Assert.NotNull(button));
        Assert.True(window.MinWidth >= 700, $"About MinWidth is {window.MinWidth}.");

        // The headless fallback font advances roughly one em per character, so the same content
        // is about twice as wide and tall as on a real desktop. Give the dialog the room it would
        // get on a normal screen before checking that nothing needs to scroll and all actions
        // share one row.
        var required = buttons.Sum(button => button!.Bounds.Width) + buttons.Length * 8 + 80;
        window.Width = Math.Max(window.Width, required);
        Dispatcher.UIThread.RunJobs();

        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.Equal(ScrollBarVisibility.Auto, scroll.VerticalScrollBarVisibility);
        Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
        Assert.True(
            scroll.Extent.Width <= scroll.Viewport.Width + 1,
            $"About content is clipped: extent {scroll.Extent.Width} > viewport {scroll.Viewport.Width}.");

        var panel = window.GetVisualDescendants().OfType<WrapPanel>().First();
        var tops = buttons
            .Select(button => button!.TranslatePoint(new Avalonia.Point(0, 0), panel))
            .Select(point => point!.Value.Y)
            .ToArray();
        Assert.True(
            tops.All(top => Math.Abs(top - tops[0]) <= 1),
            $"Buttons wrapped: window={window.Bounds.Width}, panel={panel.Bounds.Width}, tops=[{string.Join(", ", tops)}].");
    }

    [Fact]
    public void Every_window_declares_the_application_logo_as_its_icon()
    {
        var views = Path.Combine(RepositoryRoot(), "src", "TubeNest", "Views");
        var offenders = new List<string>();

        foreach (var file in Directory.EnumerateFiles(views, "*.axaml"))
        {
            var text = File.ReadAllText(file);
            if (!text.Contains("<Window ", StringComparison.Ordinal))
            {
                continue;
            }

            if (!text.Contains("Icon=\"/Assets/logo.png\"", StringComparison.Ordinal))
            {
                offenders.Add(Path.GetFileName(file));
            }
        }

        Assert.True(offenders.Count == 0, "Windows without the app icon: " + string.Join(", ", offenders));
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
