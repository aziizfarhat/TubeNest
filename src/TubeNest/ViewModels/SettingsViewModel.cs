using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Infrastructure;
using TubeNest.Persistence;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;

namespace TubeNest.ViewModels;

/// <summary>
/// Language and appearance settings. Used by the settings dialog; changes apply
/// immediately through the localization and theme services and are persisted.
/// </summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly IThemeService _theme;
    private readonly ISettingsService _settings;

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private ThemeOption? _selectedTheme;

    public SettingsViewModel(
        ILocalizationService localization,
        IThemeService theme,
        ISettingsService settings)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        Languages = localization.AvailableLanguages
            .Select(info => new LanguageOption(info.Code, info.DisplayName, info.NativeName))
            .ToArray();

        Themes = new[]
        {
            new ThemeOption(AppTheme.System, localization["Theme.System"]),
            new ThemeOption(AppTheme.Light, localization["Theme.Light"]),
            new ThemeOption(AppTheme.Dark, localization["Theme.Dark"]),
        };

        // Assign the backing fields so construction does not re-apply settings.
        _selectedLanguage = Languages.FirstOrDefault(option => option.Code == localization.CurrentLanguage)
            ?? Languages.FirstOrDefault();
        _selectedTheme = Themes.First(option => option.Theme == theme.Current);

        Version = AppInfo.Version;
    }

    public IReadOnlyList<LanguageOption> Languages { get; }

    public IReadOnlyList<ThemeOption> Themes { get; }

    public string Version { get; }

    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is null)
        {
            return;
        }

        _localization.SetLanguage(value.Code);
        _settings.Update(current => current with { Language = value.Code });
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null)
        {
            return;
        }

        _theme.Apply(value.Theme);
        _settings.Update(current => current with { Theme = value.Theme });
    }
}
