namespace TubeNest.Services.Localization;

/// <summary>
/// The single registry of language properties that are not stored in a catalog: writing
/// direction, CLDR plural rule and an optional font fallback hint.
/// </summary>
/// <remarks>
/// Adding a language to the application requires a JSON catalog in
/// <c>Resources/Languages</c> and one entry here. Region-qualified codes (for example
/// <c>fr-CA</c>, <c>pt-BR</c> or <c>zh-Hant</c>) resolve to their base language, so a regional
/// catalog inherits the base direction and plural rules automatically.
/// </remarks>
public static class LanguageRegistry
{
    private static readonly Dictionary<string, LanguageDefinition> Definitions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = new("en", "English", "English", LanguageDirection.LeftToRight, "en"),
            ["fr"] = new("fr", "French", "Français", LanguageDirection.LeftToRight, "fr"),
            ["ar"] = new("ar", "Arabic", "العربية", LanguageDirection.RightToLeft, "ar", "Noto Sans Arabic"),
            ["it"] = new("it", "Italian", "Italiano", LanguageDirection.LeftToRight, "it"),
            ["de"] = new("de", "German", "Deutsch", LanguageDirection.LeftToRight, "de"),
            ["es"] = new("es", "Spanish", "Español", LanguageDirection.LeftToRight, "es"),
            ["pt"] = new("pt", "Portuguese", "Português", LanguageDirection.LeftToRight, "pt", DefaultRegionalCode: "pt-BR"),
            ["ru"] = new("ru", "Russian", "Русский", LanguageDirection.LeftToRight, "ru"),
            ["uk"] = new("uk", "Ukrainian", "Українська", LanguageDirection.LeftToRight, "uk"),
            ["ja"] = new("ja", "Japanese", "日本語", LanguageDirection.LeftToRight, "ja", "Yu Gothic UI"),
            ["zh"] = new("zh", "Chinese", "中文", LanguageDirection.LeftToRight, "zh", "Microsoft YaHei UI"),
            ["ko"] = new("ko", "Korean", "한국어", LanguageDirection.LeftToRight, "ko", "Malgun Gothic"),
        };

    /// <summary>Every registered language, ordered by code.</summary>
    public static IReadOnlyList<LanguageDefinition> All { get; } =
        Definitions.Values.OrderBy(definition => definition.Code, StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Finds the definition for <paramref name="code"/>, progressively dropping regional and
    /// script subtags. Returns <c>null</c> when no base language is registered.
    /// </summary>
    public static LanguageDefinition? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var candidate = code.Trim();
        while (candidate.Length > 0)
        {
            if (Definitions.TryGetValue(candidate, out var definition))
            {
                return definition;
            }

            var separator = candidate.LastIndexOf('-');
            if (separator < 0)
            {
                separator = candidate.LastIndexOf('_');
            }

            if (separator <= 0)
            {
                break;
            }

            candidate = candidate[..separator];
        }

        return null;
    }

    /// <summary>Direction for a code, defaulting to left-to-right for an unknown language.</summary>
    public static LanguageDirection DirectionFor(string? code) =>
        Find(code)?.Direction ?? LanguageDirection.LeftToRight;

    /// <summary>Plural rule for a code, defaulting to the conservative English rule.</summary>
    public static string PluralRuleFor(string? code) => Find(code)?.PluralRuleId ?? "en";

    /// <summary>Font fallback hint for a code, when the registry defines one.</summary>
    public static string? FontFallbackFor(string? code) => Find(code)?.FontFallbackHint;
}

/// <summary>One registered language and the properties that are not catalog data.</summary>
public sealed record LanguageDefinition(
    string Code,
    string EnglishName,
    string NativeName,
    LanguageDirection Direction,
    string PluralRuleId,
    string? FontFallbackHint = null,
    string? DefaultRegionalCode = null);
