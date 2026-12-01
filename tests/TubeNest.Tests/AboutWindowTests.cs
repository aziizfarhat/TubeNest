using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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

        window.Close();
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
