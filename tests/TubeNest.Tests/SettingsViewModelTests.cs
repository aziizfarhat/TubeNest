using TubeNest.Infrastructure;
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
        return (new SettingsViewModel(localization, theme, TestData.CreateAccent(), new RecordingSettingsService(), new InMemorySecretsStore(), new FakeYouTubeService()), localization, theme);
    }

    [Fact]
    public void Languages_are_offered_in_catalog_order()
    {
        var (viewModel, _, _) = Create();

        Assert.Equal(
            new[] { "ar", "de", "en", "es", "fr", "it", "ja", "ko", "pt-BR", "ru", "uk", "zh-CN" },
            viewModel.Languages.Select(option => option.Code));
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
    public void Selecting_arabic_switches_direction_and_persists_it()
    {
        var settings = new RecordingSettingsService();
        var localization = TestData.CreateLocalization();
        var viewModel = new SettingsViewModel(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            settings,
            new InMemorySecretsStore(),
            new FakeYouTubeService());

        viewModel.SelectedLanguage = viewModel.Languages.Single(option => option.Code == "ar");

        Assert.Equal("ar", localization.CurrentLanguage);
        Assert.Equal(LanguageDirection.RightToLeft, localization.CurrentLanguageInfo.Direction);
        Assert.Equal("ar", settings.Current.Language);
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
            TestData.CreateAccent(),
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
            TestData.CreateAccent(),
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

        var viewModel = new SettingsViewModel(localization, theme, TestData.CreateAccent(), settings, new InMemorySecretsStore(), new FakeYouTubeService());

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

        var viewModel = new SettingsViewModel(localization, theme, TestData.CreateAccent(), new RecordingSettingsService(), new InMemorySecretsStore(), new FakeYouTubeService());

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

        Assert.Equal(AppInfo.Version, viewModel.Version);
    }

    private static SettingsViewModel CreateWithAccent(
        RecordingAccentApplier applier,
        RecordingSettingsService? settings = null,
        LocalizationService? localization = null,
        ThemeService? theme = null,
        AccentService? accent = null)
    {
        return new SettingsViewModel(
            localization ?? TestData.CreateLocalization(),
            theme ?? new ThemeService(new RecordingThemeApplier()),
            accent ?? new AccentService(applier),
            settings ?? new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());
    }

    [Fact]
    public void Accent_presets_are_offered_with_localized_names()
    {
        var viewModel = CreateWithAccent(new RecordingAccentApplier());

        Assert.Equal(AccentPresetCatalog.All.Count, viewModel.AccentPresets.Count);
        Assert.Equal("#6C5CE7", viewModel.AccentPresets[0].Hex);
        Assert.Equal("Violet", viewModel.AccentPresets[0].Label.Value);
        Assert.False(viewModel.AccentPresets[0].IsSelected);
    }

    [Fact]
    public void Selecting_a_preset_applies_and_persists_it()
    {
        var applier = new RecordingAccentApplier();
        var settings = new RecordingSettingsService();
        var viewModel = CreateWithAccent(applier, settings);
        var blue = viewModel.AccentPresets.Single(option => option.Hex == "#2563EB");

        viewModel.SelectAccentCommand.Execute(blue);

        Assert.Equal("#2563EB", settings.Current.AccentColor);
        Assert.Equal("#2563EB", AccentColorParser.ToHex(applier.Last!.Accent));
        Assert.True(blue.IsSelected);
        Assert.False(viewModel.HasAccentError);
        Assert.Equal("#2563EB", viewModel.AccentHexInput);
    }

    [Fact]
    public void A_custom_hex_value_is_normalized_and_persisted()
    {
        var applier = new RecordingAccentApplier();
        var settings = new RecordingSettingsService();
        var viewModel = CreateWithAccent(applier, settings);
        viewModel.AccentHexInput = "  #123456 ";

        viewModel.ApplyCustomAccentCommand.Execute(null);

        Assert.Equal("#123456", settings.Current.AccentColor);
        Assert.Equal("#123456", viewModel.AccentHexInput);
        Assert.False(viewModel.HasAccentError);
        Assert.All(viewModel.AccentPresets, option => Assert.False(option.IsSelected));
    }

    [Fact]
    public void An_invalid_custom_value_reports_a_localized_error_and_changes_nothing()
    {
        var applier = new RecordingAccentApplier();
        var settings = new RecordingSettingsService();
        var localization = TestData.CreateLocalization();
        var viewModel = CreateWithAccent(applier, settings, localization);
        viewModel.AccentHexInput = "not-a-color";

        viewModel.ApplyCustomAccentCommand.Execute(null);

        Assert.True(viewModel.HasAccentError);
        Assert.Contains("#RRGGBB", viewModel.AccentError);
        Assert.Empty(applier.Applied);
        Assert.Null(settings.Current.AccentColor);

        localization.SetLanguage("fr");

        Assert.Contains("#RRGGBB", viewModel.AccentError);
        Assert.Contains("Utilisez", viewModel.AccentError);
    }

    [Fact]
    public void Reset_removes_the_accent_and_persists_the_default()
    {
        var applier = new RecordingAccentApplier();
        var settings = new RecordingSettingsService(new AppSettings { AccentColor = "#16A34A" });
        var accent = new AccentService(applier);
        accent.Apply("#16A34A");
        var viewModel = CreateWithAccent(applier, settings, accent: accent);
        var green = viewModel.AccentPresets.Single(option => option.Hex == "#16A34A");
        Assert.True(green.IsSelected);

        viewModel.ResetAccentCommand.Execute(null);

        Assert.Null(settings.Current.AccentColor);
        Assert.Equal(1, applier.Resets);
        Assert.All(viewModel.AccentPresets, option => Assert.False(option.IsSelected));
        Assert.Equal(string.Empty, viewModel.AccentHexInput);
    }

    [Fact]
    public void A_stored_accent_is_preselected_without_rewriting_settings()
    {
        var settings = new RecordingSettingsService(new AppSettings { AccentColor = "#E11D48" });

        var viewModel = CreateWithAccent(new RecordingAccentApplier(), settings);

        Assert.Equal("#E11D48", viewModel.AccentHexInput);
        Assert.True(viewModel.AccentPresets.Single(option => option.Hex == "#E11D48").IsSelected);
        Assert.Equal(0, settings.UpdateCount);
    }

    [Fact]
    public void An_external_accent_change_updates_the_existing_selectors()
    {
        var accent = TestData.CreateAccent();
        var viewModel = CreateWithAccent(new RecordingAccentApplier(), accent: accent);

        accent.Apply("#123456");

        Assert.Equal("#123456", viewModel.AccentHexInput);
        Assert.True(viewModel.IsCustomAccentSelected);
        Assert.All(viewModel.AccentPresets, option => Assert.False(option.IsSelected));

        accent.Apply("#0D9488");

        Assert.Equal("#0D9488", viewModel.AccentHexInput);
        Assert.False(viewModel.IsCustomAccentSelected);
        Assert.True(viewModel.AccentPresets.Single(option => option.Hex == "#0D9488").IsSelected);
    }

    [Fact]
    public void An_external_theme_and_language_change_update_the_existing_selectors()
    {
        var localization = TestData.CreateLocalization();
        var theme = new ThemeService(new RecordingThemeApplier());
        var viewModel = CreateWithAccent(
            new RecordingAccentApplier(),
            localization: localization,
            theme: theme);

        theme.Apply(AppTheme.Dark);
        localization.SetLanguage("fr");

        Assert.Equal(AppTheme.Dark, viewModel.SelectedTheme?.Theme);
        Assert.Equal("fr", viewModel.SelectedLanguage?.Code);
    }

    [Fact]
    public void Reopening_settings_shows_the_current_accent_theme_and_language()
    {
        var localization = TestData.CreateLocalization();
        var theme = new ThemeService(new RecordingThemeApplier());
        var accent = TestData.CreateAccent();
        var settings = new RecordingSettingsService();

        _ = CreateWithAccent(
            new RecordingAccentApplier(),
            settings,
            localization,
            theme,
            accent);

        accent.Apply("#123456");
        theme.Apply(AppTheme.Dark);
        localization.SetLanguage("fr");
        settings.Update(current => current with
        {
            AccentColor = "#123456",
            Theme = AppTheme.Dark,
            Language = "fr",
        });

        var reopened = CreateWithAccent(
            new RecordingAccentApplier(),
            settings,
            localization,
            theme,
            accent);

        Assert.Equal("#123456", reopened.AccentHexInput);
        Assert.True(reopened.IsCustomAccentSelected);
        Assert.Equal(AppTheme.Dark, reopened.SelectedTheme?.Theme);
        Assert.Equal("fr", reopened.SelectedLanguage?.Code);
    }
}

