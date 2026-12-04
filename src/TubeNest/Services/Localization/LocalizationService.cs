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
    private LanguageInfo _currentLanguageInfo;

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

        _currentLanguageInfo = initialLanguage is not null && _catalogs.TryGetValue(initialLanguage, out var initial)
            ? initial.Info
            : _catalogs[FallbackLanguageCode].Info;

        // Pre-create every known key so language switches update a stable set of entries.
        foreach (var key in list.SelectMany(catalog => catalog.Strings.Keys).Distinct(StringComparer.Ordinal))
        {
            _strings[key] = new LocalizedString(key, Resolve(key));
        }
    }

    public string CurrentLanguage => _currentLanguageInfo.Code;

    public LanguageInfo CurrentLanguageInfo => _currentLanguageInfo;

    public LanguageDirection Direction => _currentLanguageInfo.Direction;

    public IReadOnlyList<LanguageInfo> AvailableLanguages { get; }

    public event EventHandler? LanguageChanged;

    public LocalizedString this[string key] => GetEntry(key);

    public string Get(string key) => GetEntry(key).Value;

    public string GetCounted(string keyBase, int count)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyBase);

        var category = LocalizationPlural.SelectRule(_currentLanguageInfo.PluralRule, count);
        return ResolveCounted(keyBase, category);
    }

    public string FormatCounted(string keyBase, int count) =>
        string.Format(LocalizedFormat.CultureFor(CurrentLanguage), GetCounted(keyBase, count), count);

    public string? ResolveLanguageCode(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return null;
        }

        var candidate = languageCode.Trim();
        if (_catalogs.TryGetValue(candidate, out var exact))
        {
            return exact.Info.Code;
        }

        var definition = LanguageRegistry.Find(candidate);
        if (definition is null)
        {
            return null;
        }

        if (_catalogs.TryGetValue(definition.Code, out var baseCatalog))
        {
            return baseCatalog.Info.Code;
        }

        if (definition.DefaultRegionalCode is not null &&
            _catalogs.TryGetValue(definition.DefaultRegionalCode, out var defaultRegional))
        {
            return defaultRegional.Info.Code;
        }

        // A base code with only regional catalogs loaded (for example "pt" with "pt-BR")
        // resolves to the first regional catalog in stable code order.
        return _catalogs.Values
            .Where(catalog => string.Equals(
                LanguageRegistry.Find(catalog.Info.Code)?.Code,
                definition.Code,
                StringComparison.OrdinalIgnoreCase))
            .OrderBy(catalog => catalog.Info.Code, StringComparer.Ordinal)
            .Select(catalog => catalog.Info.Code)
            .FirstOrDefault();
    }

    public void SetLanguage(string languageCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);

        var resolved = ResolveLanguageCode(languageCode);
        if (resolved is null || !_catalogs.TryGetValue(resolved, out var catalog))
        {
            throw new ArgumentException($"Unknown language '{languageCode}'.", nameof(languageCode));
        }

        if (string.Equals(catalog.Info.Code, CurrentLanguage, StringComparison.Ordinal))
        {
            return;
        }

        _currentLanguageInfo = catalog.Info;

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
        if (_catalogs.TryGetValue(CurrentLanguage, out var current) &&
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

    /// <summary>
    /// Resolves the exact CLDR variant, then <c>.Other</c> in the active language, then the same
    /// two candidates in English. This keeps a partially translated catalog useful.
    /// </summary>
    private string ResolveCounted(string keyBase, PluralCategory category)
    {
        var exact = keyBase + "." + LocalizationPlural.Suffix(category);
        var other = keyBase + "." + LocalizationPlural.Suffix(PluralCategory.Other);

        foreach (var code in new[] { CurrentLanguage, FallbackLanguageCode })
        {
            if (!_catalogs.TryGetValue(code, out var catalog))
            {
                continue;
            }

            if (catalog.Strings.TryGetValue(exact, out var variant))
            {
                return variant;
            }

            if (catalog.Strings.TryGetValue(other, out var fallback))
            {
                return fallback;
            }
        }

        return keyBase;
    }
}
