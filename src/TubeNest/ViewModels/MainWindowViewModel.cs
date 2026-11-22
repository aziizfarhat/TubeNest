using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;

namespace TubeNest.ViewModels;

/// <summary>
/// View model for the application shell. Phase 1 exposes the working language and
/// theme selectors; navigation and the channel library arrive in later phases.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly IThemeService _theme;

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private ThemeOption? _selectedTheme;

    public MainWindowViewModel(ILocalizationService localization, IThemeService theme)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));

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
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null)
        {
            return;
        }

        _theme.Apply(value.Theme);
    }
}
