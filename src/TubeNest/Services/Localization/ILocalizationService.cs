namespace TubeNest.Services.Localization;

/// <summary>
/// Provides localized strings and lets the user switch language at runtime.
/// </summary>
public interface ILocalizationService
{
    /// <summary>Code of the language currently displayed.</summary>
    string CurrentLanguage { get; }

    /// <summary>Languages discovered from the embedded catalogs, ordered by code.</summary>
    IReadOnlyList<LanguageInfo> AvailableLanguages { get; }

    /// <summary>
    /// Returns the observable entry for <paramref name="key"/>. The entry is created on
    /// demand, so unknown keys never throw; they resolve to the key itself.
    /// </summary>
    LocalizedString this[string key] { get; }

    /// <summary>Current value for <paramref name="key"/>.</summary>
    string Get(string key);

    /// <summary>Switches language. Throws when the code is not a loaded language.</summary>
    void SetLanguage(string languageCode);

    /// <summary>Raised after the current language changed and all entries were updated.</summary>
    event EventHandler? LanguageChanged;
}
