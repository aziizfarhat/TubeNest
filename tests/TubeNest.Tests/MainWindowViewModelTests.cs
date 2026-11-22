using TubeNest.Infrastructure;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class MainWindowViewModelTests
{
    private static (MainWindowViewModel ViewModel, LocalizationService Localization, ThemeService Theme) Create()
    {
        var localization = new LocalizationService(
            LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly));
        var theme = new ThemeService(new RecordingThemeApplier());
        return (new MainWindowViewModel(localization, theme), localization, theme);
    }

    [Fact]
    public void Languages_are_offered_in_catalog_order()
    {
        var (viewModel, _, _) = Create();

        Assert.Equal(new[] { "en", "fr" }, viewModel.Languages.Select(option => option.Code));
        Assert.Equal("en", viewModel.SelectedLanguage?.Code);
    }

    [Fact]
    public void Selecting_a_language_switches_the_localization_service()
    {
        var (viewModel, localization, _) = Create();
        var french = viewModel.Languages.Single(option => option.Code == "fr");

        viewModel.SelectedLanguage = french;

        Assert.Equal("fr", localization.CurrentLanguage);
    }

    [Fact]
    public void Selecting_a_theme_applies_it()
    {
        var (viewModel, _, theme) = Create();
        var dark = viewModel.Themes.Single(option => option.Theme == AppTheme.Dark);

        viewModel.SelectedTheme = dark;

        Assert.Equal(AppTheme.Dark, theme.Current);
    }

    [Fact]
    public void Theme_labels_follow_the_active_language()
    {
        var (viewModel, localization, _) = Create();
        var system = viewModel.Themes.Single(option => option.Theme == AppTheme.System);
        Assert.Equal("System", system.Label.Value);

        localization.SetLanguage("fr");

        Assert.Equal("Système", system.Label.Value);
        Assert.Equal("Clair", viewModel.Themes.Single(o => o.Theme == AppTheme.Light).Label.Value);
    }

    [Fact]
    public void Version_matches_the_assembly_version()
    {
        var (viewModel, _, _) = Create();

        Assert.Equal("0.1.0", viewModel.Version);
    }
}
