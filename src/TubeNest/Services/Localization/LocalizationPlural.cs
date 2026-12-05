namespace TubeNest.Services.Localization;

/// <summary>
/// Selects the CLDR plural form for counted strings. French keeps zero in the singular
/// ("0 chaîne"), English uses the plural for zero ("0 channels"), and Arabic has six forms.
/// </summary>
public static class LocalizationPlural
{
    /// <summary>Catalog bases whose counted strings have CLDR variants.</summary>
    public static readonly IReadOnlyList<string> CountedKeys = new[]
    {
        "Count.Channels",
        "Category.DeleteChannels",
    };

    /// <summary>Every CLDR category, used by audits and tests.</summary>
    public static readonly IReadOnlyList<PluralCategory> Categories = new[]
    {
        PluralCategory.Zero,
        PluralCategory.One,
        PluralCategory.Two,
        PluralCategory.Few,
        PluralCategory.Many,
        PluralCategory.Other,
    };

    /// <summary>Selects the plural category for a language code and integer count.</summary>
    public static PluralCategory Select(string? languageCode, int count) =>
        PluralRules.Select(LanguageRegistry.PluralRuleFor(languageCode), count);

    /// <summary>
    /// Categories a catalog for <paramref name="languageCode"/> must define. Japanese, Chinese
    /// and Korean only use <c>Other</c> in CLDR; English needs <c>One</c> and <c>Other</c>; the
    /// other shipped languages need the categories their rules can select.
    /// </summary>
    public static IReadOnlySet<PluralCategory> RequiredCategoriesFor(string? languageCode) =>
        PluralRules.Categories(LanguageRegistry.PluralRuleFor(languageCode));

    /// <summary>
    /// True when <paramref name="key"/> is a counted variant such as
    /// <c>Count.Channels.Many</c>. <c>Category.DeleteChannels.None</c> is not a plural variant.
    /// </summary>
    public static bool IsCountedVariant(
        string key,
        out string keyBase,
        out PluralCategory category)
    {
        ArgumentNullException.ThrowIfNull(key);

        foreach (var candidate in CountedKeys)
        {
            if (!key.StartsWith(candidate + ".", StringComparison.Ordinal))
            {
                continue;
            }

            var suffix = key[(candidate.Length + 1)..];
            if (Enum.TryParse(suffix, ignoreCase: false, out category) &&
                Enum.IsDefined(category))
            {
                keyBase = candidate;
                return true;
            }
        }

        keyBase = string.Empty;
        category = PluralCategory.Other;
        return false;
    }

    /// <summary>Selects the plural category for an already resolved plural rule id.</summary>
    public static PluralCategory SelectRule(string? pluralRuleId, int count) =>
        PluralRules.Select(pluralRuleId, count);

    /// <summary>True when <paramref name="count"/> takes the singular form in that language.</summary>
    public static bool IsSingular(string? languageCode, int count) =>
        Select(languageCode, count) == PluralCategory.One;

    /// <summary>True for French and its regional variants (for example <c>fr-CA</c>).</summary>
    public static bool IsFrench(string? languageCode) =>
        languageCode is not null &&
        languageCode.StartsWith("fr", StringComparison.OrdinalIgnoreCase);

    /// <summary>The catalog suffix for a category, for example <c>One</c>.</summary>
    public static string Suffix(PluralCategory category) => category.ToString();
}
