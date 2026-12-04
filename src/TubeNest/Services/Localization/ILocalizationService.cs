namespace TubeNest.Services.Localization;

/// <summary>
/// Provides localized strings and lets the user switch language at runtime.
/// </summary>
public interface ILocalizationService
{
    /// <summary>Code of the language currently displayed.</summary>
    string CurrentLanguage { get; }

    /// <summary>Metadata of the language currently displayed, including its direction.</summary>
    LanguageInfo CurrentLanguageInfo { get; }

    /// <summary>Writing direction of the current language.</summary>
    LanguageDirection Direction { get; }

    /// <summary>Languages discovered from the embedded catalogs, ordered by code.</summary>
    IReadOnlyList<LanguageInfo> AvailableLanguages { get; }

    /// <summary>
    /// Returns the observable entry for <paramref name="key"/>. The entry is created on
    /// demand, so unknown keys never throw; they resolve to the key itself.
    /// </summary>
    LocalizedString this[string key] { get; }

    /// <summary>Current value for <paramref name="key"/>.</summary>
    string Get(string key);

    /// <summary>
    /// Resolves a counted string such as <c>Count.Channels</c> to its CLDR variant
    /// (<c>.Zero</c> … <c>.Other</c>), falling back to <c>.Other</c> and then to English.
    /// </summary>
    string GetCounted(string keyBase, int count);

    /// <summary>Resolves and formats a counted string with the active language's culture.</summary>
    string FormatCounted(string keyBase, int count);

    /// <summary>
    /// Resolves a requested BCP-47 code to the code of a loaded catalog. Exact codes win,
    /// then the registered base language, then the language's default regional catalog
    /// (for example <c>pt</c> → <c>pt-BR</c>). Returns <c>null</c> when nothing matches.
    /// </summary>
    string? ResolveLanguageCode(string? languageCode);

    /// <summary>
    /// Switches language. Region-qualified codes resolve through
    /// <see cref="ResolveLanguageCode"/>; unknown codes throw.
    /// </summary>
    void SetLanguage(string languageCode);

    /// <summary>Raised after the current language changed and all entries were updated.</summary>
    event EventHandler? LanguageChanged;
}
