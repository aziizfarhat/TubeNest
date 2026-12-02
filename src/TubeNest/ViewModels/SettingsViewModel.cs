using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;

namespace TubeNest.ViewModels;

/// <summary>The four states shown next to the YouTube API key field.</summary>
public enum YouTubeApiStatus
{
    /// <summary>No key is stored.</summary>
    NotConfigured,

    /// <summary>A key is stored but has not been tested in this session.</summary>
    Configured,

    /// <summary>A test or save is in progress.</summary>
    Working,

    /// <summary>The last test or save failed.</summary>
    Error,
}

/// <summary>
/// Language, appearance and YouTube API settings. Used by the settings dialog; changes apply
/// immediately through the localization and theme services and are persisted.
/// </summary>
/// <remarks>
/// The API key is read from and written to <c>secrets.json</c> only. It is never placed in
/// <c>settings.json</c>, never logged, and never included in an error message.
/// </remarks>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly IThemeService _theme;
    private readonly IAccentService _accent;
    private readonly ISettingsService _settings;
    private readonly ISecretsStore _secrets;
    private readonly IYouTubeService _youtube;

    [ObservableProperty]
    private LanguageOption? _selectedLanguage;

    [ObservableProperty]
    private ThemeOption? _selectedTheme;

    /// <summary>
    /// The key typed by the user. Starts empty even when a key is stored, so the stored secret
    /// is never round-tripped into the UI.
    /// </summary>
    [ObservableProperty]
    private string _apiKey = string.Empty;

    [ObservableProperty]
    private bool _hasApiKey;

    [ObservableProperty]
    private YouTubeApiStatus _apiStatus;

    [ObservableProperty]
    private bool _isApiBusy;

    /// <summary>The custom accent currently typed in the hex field.</summary>
    [ObservableProperty]
    private string _accentHexInput = string.Empty;

    [ObservableProperty]
    private bool _hasAccentError;

    [ObservableProperty]
    private string _accentError = string.Empty;

    private string? _apiErrorKey;
    private bool _syncingSelection;

    public SettingsViewModel(
        ILocalizationService localization,
        IThemeService theme,
        IAccentService accent,
        ISettingsService settings,
        ISecretsStore secrets,
        IYouTubeService youtube,
        LibraryTransferService? libraryTransfer = null)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _accent = accent ?? throw new ArgumentNullException(nameof(accent));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        _youtube = youtube ?? throw new ArgumentNullException(nameof(youtube));

        Languages = localization.AvailableLanguages
            .Select(info => new LanguageOption(info.Code, info.DisplayName, info.NativeName))
            .ToArray();

        Themes = new[]
        {
            new ThemeOption(AppTheme.System, localization["Theme.System"]),
            new ThemeOption(AppTheme.Light, localization["Theme.Light"]),
            new ThemeOption(AppTheme.Dark, localization["Theme.Dark"]),
        };

        AccentPresets = AccentPresetCatalog.All
            .Select(preset => new AccentOption(preset, localization[preset.NameKey], SelectAccentCommand))
            .ToArray();

        // Assign the backing fields so construction does not re-apply settings.
        _selectedLanguage = Languages.FirstOrDefault(option => option.Code == localization.CurrentLanguage)
            ?? Languages.FirstOrDefault();
        _selectedTheme = Themes.First(option => option.Theme == theme.Current);

        var initialAccent = accent.Current ?? settings.Current.AccentColor;
        if (initialAccent is not null && AccentColorParser.TryParse(initialAccent, out var initialColor))
        {
            var normalized = AccentColorParser.ToHex(initialColor);
            AccentHexInput = normalized;
            UpdateAccentSelection(normalized);
        }

        Version = AppInfo.Version;

        Library = new LibraryTransferViewModel(libraryTransfer, localization);

        _hasApiKey = !string.IsNullOrWhiteSpace(_secrets.Load().YoutubeApiKey);
        _apiStatus = _hasApiKey ? YouTubeApiStatus.Configured : YouTubeApiStatus.NotConfigured;

        // These services are the single source of truth. An import or any other code path may
        // change them while this dialog is closed; the selectors must follow, not cache a copy.
        _localization.LanguageChanged += OnLanguageChanged;
        _theme.Changed += OnThemeChanged;
        _accent.Changed += OnAccentChanged;
        _settings.Changed += OnSettingsChanged;
    }

    public IReadOnlyList<LanguageOption> Languages { get; }

    public IReadOnlyList<ThemeOption> Themes { get; }

    public IReadOnlyList<AccentOption> AccentPresets { get; }

    /// <summary>Export, import and backup state shown in the Library section.</summary>
    public LibraryTransferViewModel Library { get; }

    public string Version { get; }

    /// <summary>Localized status line shown under the key field.</summary>
    public string ApiStatusText => _localization.Get(ApiStatus switch
    {
        YouTubeApiStatus.NotConfigured => "Settings.YouTube.Status.NotConfigured",
        YouTubeApiStatus.Configured => "Settings.YouTube.Status.Configured",
        YouTubeApiStatus.Working => "Settings.YouTube.Status.Working",
        _ => "Settings.YouTube.Status.Error",
    });

    /// <summary>
    /// Last API failure, resolved on every read so it follows the active language instead of
    /// caching a translated string.
    /// </summary>
    public string ApiErrorMessage =>
        _apiErrorKey is null ? string.Empty : _localization.Get(_apiErrorKey);

    /// <summary>True while a save or connection test is running.</summary>
    public bool CanEditApiKey => !IsApiBusy;

    public bool CanSaveApiKey => !IsApiBusy && !string.IsNullOrWhiteSpace(ApiKey);

    public bool CanRemoveApiKey => !IsApiBusy && HasApiKey;

    public bool CanTestApiKey => !IsApiBusy && (HasApiKey || !string.IsNullOrWhiteSpace(ApiKey));

    public bool IsApiStatusOk => ApiStatus == YouTubeApiStatus.Configured;

    public bool IsApiStatusError => ApiStatus == YouTubeApiStatus.Error;

    public bool IsApiStatusBusy => ApiStatus == YouTubeApiStatus.Working;

    public bool IsApiStatusNeutral => ApiStatus == YouTubeApiStatus.NotConfigured;

    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is null || _syncingSelection)
        {
            return;
        }

        _localization.SetLanguage(value.Code);
        _settings.Update(current => current with { Language = value.Code });
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null || _syncingSelection)
        {
            return;
        }

        _theme.Apply(value.Theme);
        _settings.Update(current => current with { Theme = value.Theme });
    }

    partial void OnAccentHexInputChanged(string value)
    {
        // Typing invalidates the previous error so the message is not left over from a
        // different attempt. A programmatic sync is not typing.
        if (!_syncingSelection && HasAccentError)
        {
            ClearAccentError();
        }
    }

    partial void OnApiKeyChanged(string value) => RaiseApiCommandState();

    partial void OnHasApiKeyChanged(bool value) => RaiseApiCommandState();

    partial void OnIsApiBusyChanged(bool value) => RaiseApiCommandState();

    partial void OnApiStatusChanged(YouTubeApiStatus value)
    {
        OnPropertyChanged(nameof(ApiStatusText));
        OnPropertyChanged(nameof(IsApiStatusOk));
        OnPropertyChanged(nameof(IsApiStatusError));
        OnPropertyChanged(nameof(IsApiStatusBusy));
        OnPropertyChanged(nameof(IsApiStatusNeutral));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        SyncLanguageSelection();
        OnPropertyChanged(nameof(ApiStatusText));
        OnPropertyChanged(nameof(ApiErrorMessage));

        if (HasAccentError)
        {
            AccentError = _localization.Get("Settings.Accent.Invalid");
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e) => SyncThemeSelection();

    private void OnAccentChanged(object? sender, EventArgs e) => SyncAccentSelection();

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        SyncLanguageSelection();
        SyncThemeSelection();
        SyncAccentSelection();
    }

    private void SyncLanguageSelection()
    {
        var option = Languages.FirstOrDefault(candidate =>
            string.Equals(candidate.Code, _localization.CurrentLanguage, StringComparison.Ordinal));

        if (option is null || ReferenceEquals(option, SelectedLanguage))
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            SelectedLanguage = option;
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void SyncThemeSelection()
    {
        var option = Themes.FirstOrDefault(candidate => candidate.Theme == _theme.Current);
        if (option is null || ReferenceEquals(option, SelectedTheme))
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            SelectedTheme = option;
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void SyncAccentSelection()
    {
        var accent = _accent.Current ?? _settings.Current.AccentColor;
        string? normalized = null;
        if (!string.IsNullOrWhiteSpace(accent) && AccentColorParser.TryParse(accent, out var color))
        {
            normalized = AccentColorParser.ToHex(color);
        }

        _syncingSelection = true;
        try
        {
            AccentHexInput = normalized ?? string.Empty;
        }
        finally
        {
            _syncingSelection = false;
        }

        UpdateAccentSelection(normalized);
    }

    /// <summary>True when the active accent is not one of the preset swatches.</summary>
    public bool IsCustomAccentSelected
    {
        get
        {
            var accent = _accent.Current ?? _settings.Current.AccentColor;
            if (string.IsNullOrWhiteSpace(accent))
            {
                return false;
            }

            return !AccentPresets.Any(option =>
                string.Equals(option.Hex, accent, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Applies one of the swatches shown in the appearance section.</summary>
    [RelayCommand]
    private void SelectAccent(AccentOption? option)
    {
        if (option is not null)
        {
            ApplyAccent(option.Hex);
        }
    }

    /// <summary>Applies the value typed in the custom color field.</summary>
    [RelayCommand]
    private void ApplyCustomAccent()
    {
        if (!AccentColorParser.TryParse(AccentHexInput, out var color))
        {
            ShowAccentError();
            return;
        }

        ApplyAccent(AccentColorParser.ToHex(color));
    }

    /// <summary>Restores the accent shipped with the theme.</summary>
    [RelayCommand]
    private void ResetAccent() => ApplyAccent(null);

    private void ApplyAccent(string? accentHex)
    {
        try
        {
            _accent.Apply(accentHex);
        }
        catch (ArgumentException)
        {
            ShowAccentError();
            return;
        }

        ClearAccentError();
        AccentHexInput = _accent.Current ?? string.Empty;
        UpdateAccentSelection(_accent.Current);
        _settings.Update(current => current with { AccentColor = _accent.Current });
    }

    private void UpdateAccentSelection(string? accentHex)
    {
        foreach (var option in AccentPresets)
        {
            option.IsSelected = string.Equals(option.Hex, accentHex, StringComparison.OrdinalIgnoreCase);
        }

        OnPropertyChanged(nameof(IsCustomAccentSelected));
    }

    private void ShowAccentError()
    {
        HasAccentError = true;
        AccentError = _localization.Get("Settings.Accent.Invalid");
    }

    private void ClearAccentError()
    {
        HasAccentError = false;
        AccentError = string.Empty;
    }

    private void RaiseApiCommandState()
    {
        OnPropertyChanged(nameof(CanEditApiKey));
        OnPropertyChanged(nameof(CanSaveApiKey));
        OnPropertyChanged(nameof(CanRemoveApiKey));
        OnPropertyChanged(nameof(CanTestApiKey));
    }

    /// <summary>Stores the typed key in <c>secrets.json</c> and clears the input field.</summary>
    [RelayCommand]
    private async Task SaveApiKeyAsync()
    {
        var key = ApiKey.Trim();
        if (key.Length == 0 || IsApiBusy)
        {
            return;
        }

        IsApiBusy = true;
        ApiStatus = YouTubeApiStatus.Working;
        SetApiError(null);
        try
        {
            await _secrets.SaveAsync(new AppSecrets { YoutubeApiKey = key }).ConfigureAwait(true);
            ApiKey = string.Empty;
            HasApiKey = true;
            ApiStatus = YouTubeApiStatus.Configured;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ApiStatus = YouTubeApiStatus.Error;
            SetApiError("Settings.YouTube.Error.SaveFailed");
        }
        finally
        {
            IsApiBusy = false;
        }
    }

    /// <summary>Removes the stored key. The input field is cleared too.</summary>
    [RelayCommand]
    private async Task RemoveApiKeyAsync()
    {
        if (IsApiBusy)
        {
            return;
        }

        IsApiBusy = true;
        try
        {
            await _secrets.SaveAsync(new AppSecrets { YoutubeApiKey = null }).ConfigureAwait(true);
            ApiKey = string.Empty;
            HasApiKey = false;
            ApiStatus = YouTubeApiStatus.NotConfigured;
            SetApiError(null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ApiStatus = YouTubeApiStatus.Error;
            SetApiError("Settings.YouTube.Error.SaveFailed");
        }
        finally
        {
            IsApiBusy = false;
        }
    }

    /// <summary>
    /// Tests the typed key when one is present, otherwise the stored key. Reports the specific
    /// failure without ever echoing the key or the request URL.
    /// </summary>
    [RelayCommand]
    private async Task TestApiKeyAsync()
    {
        if (IsApiBusy)
        {
            return;
        }

        IsApiBusy = true;
        ApiStatus = YouTubeApiStatus.Working;
        SetApiError(null);
        try
        {
            var candidate = string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey.Trim();
            await _youtube.TestConnectionAsync(candidate).ConfigureAwait(true);
            ApiStatus = YouTubeApiStatus.Configured;
            SetApiError("Settings.YouTube.Status.Valid");
        }
        catch (YouTubeApiException exception)
        {
            ApiStatus = YouTubeApiStatus.Error;
            SetApiError(ApiFailureKey(exception.Failure));
        }
        finally
        {
            IsApiBusy = false;
        }
    }

    private void SetApiError(string? key)
    {
        _apiErrorKey = key;
        OnPropertyChanged(nameof(ApiErrorMessage));
    }

    private static string ApiFailureKey(YouTubeApiFailure failure) => failure switch
    {
        YouTubeApiFailure.NotConfigured => "Settings.YouTube.Error.NotConfigured",
        YouTubeApiFailure.InvalidKey => "Settings.YouTube.Error.InvalidKey",
        YouTubeApiFailure.ApiNotEnabled => "Settings.YouTube.Error.NotEnabled",
        YouTubeApiFailure.QuotaExceeded => "Settings.YouTube.Error.Quota",
        YouTubeApiFailure.ChannelNotFound => "Settings.YouTube.Error.NotFound",
        YouTubeApiFailure.UnsupportedUrl => "Settings.YouTube.Error.UnsupportedUrl",
        YouTubeApiFailure.Timeout => "Settings.YouTube.Error.Timeout",
        YouTubeApiFailure.NetworkFailure => "Settings.YouTube.Error.Network",
        _ => "Settings.YouTube.Error.Unexpected",
    };
}
