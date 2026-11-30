using TubeNest.Models;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class SettingsViewModelTests
{
    private static (SettingsViewModel ViewModel, LocalizationService Localization, ThemeService Theme) Create()
    {
        var localization = TestData.CreateLocalization();
        var theme = new ThemeService(new RecordingThemeApplier());
        return (new SettingsViewModel(localization, theme, new RecordingSettingsService(), new InMemorySecretsStore(), new FakeYouTubeService()), localization, theme);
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
    public void Selecting_a_language_persists_it()
    {
        var settings = new RecordingSettingsService();
        var viewModel = new SettingsViewModel(
            TestData.CreateLocalization(),
            new ThemeService(new RecordingThemeApplier()),
            settings,
            new InMemorySecretsStore(),
            new FakeYouTubeService());

        viewModel.SelectedLanguage = viewModel.Languages.Single(option => option.Code == "fr");

        Assert.Equal("fr", settings.Current.Language);
    }

    [Fact]
    public void Selecting_a_theme_persists_it()
    {
        var settings = new RecordingSettingsService();
        var viewModel = new SettingsViewModel(
            TestData.CreateLocalization(),
            new ThemeService(new RecordingThemeApplier()),
            settings,
            new InMemorySecretsStore(),
            new FakeYouTubeService());

        viewModel.SelectedTheme = viewModel.Themes.Single(option => option.Theme == AppTheme.Dark);

        Assert.Equal(AppTheme.Dark, settings.Current.Theme);
    }

    [Fact]
    public void Construction_does_not_rewrite_the_stored_settings()
    {
        var settings = new RecordingSettingsService(new AppSettings
        {
            Language = "fr",
            Theme = AppTheme.Dark,
        });
        var localization = TestData.CreateLocalization();
        localization.SetLanguage("fr");
        var theme = new ThemeService(new RecordingThemeApplier());
        theme.Apply(AppTheme.Dark);

        var viewModel = new SettingsViewModel(localization, theme, settings, new InMemorySecretsStore(), new FakeYouTubeService());

        Assert.Equal("fr", viewModel.SelectedLanguage?.Code);
        Assert.Equal(AppTheme.Dark, viewModel.SelectedTheme?.Theme);
        Assert.Equal("fr", settings.Current.Language);
        Assert.Equal(AppTheme.Dark, settings.Current.Theme);
    }

    [Fact]
    public void Current_theme_is_selected_on_construction()
    {
        var localization = TestData.CreateLocalization();
        var theme = new ThemeService(new RecordingThemeApplier());
        theme.Apply(AppTheme.Dark);

        var viewModel = new SettingsViewModel(localization, theme, new RecordingSettingsService(), new InMemorySecretsStore(), new FakeYouTubeService());

        Assert.Equal(AppTheme.Dark, viewModel.SelectedTheme?.Theme);
    }

    [Fact]
    public void Theme_labels_follow_the_active_language()
    {
        var (viewModel, localization, _) = Create();
        var system = viewModel.Themes.Single(option => option.Theme == AppTheme.System);
        Assert.Equal("System", system.Label.Value);

        localization.SetLanguage("fr");

        Assert.Equal("Système", system.Label.Value);
        Assert.Equal("Clair", viewModel.Themes.Single(option => option.Theme == AppTheme.Light).Label.Value);
        Assert.Equal("Sombre", viewModel.Themes.Single(option => option.Theme == AppTheme.Dark).Label.Value);
    }

    [Fact]
    public void Setting_a_selection_to_null_is_ignored()
    {
        var (viewModel, localization, theme) = Create();

        viewModel.SelectedLanguage = null;
        viewModel.SelectedTheme = null;

        Assert.Equal("en", localization.CurrentLanguage);
        Assert.Equal(AppTheme.System, theme.Current);
    }

    [Fact]
    public void Version_matches_the_assembly_version()
    {
        var (viewModel, _, _) = Create();

        Assert.Equal("0.1.0", viewModel.Version);
    }
}

