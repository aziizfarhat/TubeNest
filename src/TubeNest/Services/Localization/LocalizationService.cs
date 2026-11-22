namespace TubeNest.Services.Localization;

/// <summary>
/// Resolves keys against the current language, then the fallback language, then the key itself.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    /// <summary>Language used when a key is missing from the current catalog.</summary>
    public const string FallbackLanguageCode = "en";

    private readonly Dictionary<string, LanguageCatalog> _catalogs;
    private readonly Dictionary<string, LocalizedString> _strings = new(StringComparer.Ordinal);
    private string _currentLanguage;

    public LocalizationService(IEnumerable<LanguageCatalog> catalogs, string? initialLanguage = null)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        var list = catalogs.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("At least one language catalog is required.", nameof(catalogs));
        }

        _catalogs = new Dictionary<string, LanguageCatalog>(StringComparer.OrdinalIgnoreCase);
        foreach (var catalog in list)
        {
            _catalogs[catalog.Info.Code] = catalog;
        }

        if (!_catalogs.ContainsKey(FallbackLanguageCode))
        {
            throw new ArgumentException(
                $"The fallback language '{FallbackLanguageCode}' must be provided.",
                nameof(catalogs));
        }

        AvailableLanguages = list
            .Select(catalog => catalog.Info)
            .OrderBy(info => info.Code, StringComparer.Ordinal)
            .ToArray();

        _currentLanguage = initialLanguage is not null && _catalogs.TryGetValue(initialLanguage, out var initial)
            ? initial.Info.Code
            : FallbackLanguageCode;

        // Pre-create every known key so language switches update a stable set of entries.
        foreach (var key in list.SelectMany(catalog => catalog.Strings.Keys).Distinct(StringComparer.Ordinal))
        {
            _strings[key] = new LocalizedString(key, Resolve(key));
        }
    }

    public string CurrentLanguage => _currentLanguage;

    public IReadOnlyList<LanguageInfo> AvailableLanguages { get; }

    public event EventHandler? LanguageChanged;

    public LocalizedString this[string key] => GetEntry(key);

    public string Get(string key) => GetEntry(key).Value;

    public void SetLanguage(string languageCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);

        if (!_catalogs.TryGetValue(languageCode, out var catalog))
        {
            throw new ArgumentException($"Unknown language '{languageCode}'.", nameof(languageCode));
        }

        if (string.Equals(catalog.Info.Code, _currentLanguage, StringComparison.Ordinal))
        {
            return;
        }

        _currentLanguage = catalog.Info.Code;

        foreach (var entry in _strings.Values)
        {
            entry.Value = Resolve(entry.Key);
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private LocalizedString GetEntry(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (_strings.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var created = new LocalizedString(key, Resolve(key));
        _strings[key] = created;
        return created;
    }

    private string Resolve(string key)
    {
        if (_catalogs.TryGetValue(_currentLanguage, out var current) &&
            current.Strings.TryGetValue(key, out var value))
        {
            return value;
        }

        if (_catalogs.TryGetValue(FallbackLanguageCode, out var fallback) &&
            fallback.Strings.TryGetValue(key, out var fallbackValue))
        {
            return fallbackValue;
        }

        return key;
    }
}
