namespace TubeNest.Services.Localization;

/// <summary>
/// The single registry of language properties that are not stored in a catalog: writing
/// direction, CLDR plural rule and an optional font fallback hint.
/// </summary>
/// <remarks>
/// Adding a language to the application requires a JSON catalog in
/// <c>Resources/Languages</c> and one entry here. Region-qualified codes (for example
/// <c>fr-CA</c> or <c>pt-BR</c>) resolve to their base language, so a regional catalog inherits
/// the base direction, plural rules and font fallback automatically. Traditional Chinese is the
/// deliberate exception: <c>zh-TW</c>, <c>zh-HK</c>, <c>zh-MO</c> and <c>zh-Hant</c> must not
/// silently fall back to the Simplified catalog, so they resolve to no language until a real
/// Traditional Chinese catalog exists.
/// </remarks>
public static class LanguageRegistry
{
    private static readonly string[] JapaneseFontChain =
    {
        "Yu Gothic UI", "Meiryo UI", "Noto Sans CJK JP", "Hiragino Sans",
    };

    private static readonly string[] SimplifiedChineseFontChain =
    {
        "Microsoft YaHei UI", "Noto Sans CJK SC", "PingFang SC",
    };

    private static readonly string[] KoreanFontChain =
    {
        "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo",
    };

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
            ["ja"] = new(
                "ja", "Japanese", "日本語", LanguageDirection.LeftToRight, "ja", "Yu Gothic UI",
                FontFallbackChain: JapaneseFontChain),
            ["zh"] = new(
                "zh", "Chinese", "中文（简体）", LanguageDirection.LeftToRight, "zh", "Microsoft YaHei UI",
                DefaultRegionalCode: "zh-CN",
                FontFallbackChain: SimplifiedChineseFontChain),
            ["ko"] = new(
                "ko", "Korean", "한국어", LanguageDirection.LeftToRight, "ko", "Malgun Gothic",
                FontFallbackChain: KoreanFontChain),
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

        // Traditional Chinese must never inherit the Simplified catalog by dropping its
        // script or region subtag. Returning null makes the caller keep English, which is the
        // documented behaviour until a zh-Hant catalog is added.
        if (IsTraditionalChinese(candidate))
        {
            return null;
        }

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

    /// <summary>
    /// Ordered font families that cover the script of <paramref name="code"/>. Returns an empty
    /// list when the language needs no special fallback (for example English or French).
    /// </summary>
    public static IReadOnlyList<string> FontFallbackChainFor(string? code)
    {
        var definition = Find(code);
        if (definition is null)
        {
            return Array.Empty<string>();
        }

        // Only an explicit chain participates here. FontFallbackHint is documentation of the
        // single preferred family and must not reorder the shared generic fallback list, which
        // already names the Arabic and CJK families in the application's original order.
        return definition.FontFallbackChain ?? (IReadOnlyList<string>)Array.Empty<string>();
    }

    private static bool IsTraditionalChinese(string code)
    {
        var subtags = code.Split('-', '_');
        if (subtags.Length == 0 || !subtags[0].Equals("zh", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return subtags.Skip(1).Any(subtag =>
            subtag.Equals("Hant", StringComparison.OrdinalIgnoreCase) ||
            subtag.Equals("TW", StringComparison.OrdinalIgnoreCase) ||
            subtag.Equals("HK", StringComparison.OrdinalIgnoreCase) ||
            subtag.Equals("MO", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>One registered language and the properties that are not catalog data.</summary>
public sealed record LanguageDefinition(
    string Code,
    string EnglishName,
    string NativeName,
    LanguageDirection Direction,
    string PluralRuleId,
    string? FontFallbackHint = null,
    string? DefaultRegionalCode = null,
    IReadOnlyList<string>? FontFallbackChain = null);
