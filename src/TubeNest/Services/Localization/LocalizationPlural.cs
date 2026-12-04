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
