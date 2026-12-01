namespace TubeNest.Services.Localization;

/// <summary>
/// Selects singular or plural wording. French treats zero as singular ("0 chaîne"), while
/// English uses the plural for zero ("0 channels").
/// </summary>
public static class LocalizationPlural
{
    /// <summary>True when <paramref name="count"/> takes the singular form in that language.</summary>
    public static bool IsSingular(string? languageCode, int count)
    {
        if (IsFrench(languageCode))
        {
            return count is 0 or 1;
        }

        return count == 1;
    }

    /// <summary>True for French and its regional variants (for example <c>fr-CA</c>).</summary>
    public static bool IsFrench(string? languageCode) =>
        languageCode is not null &&
        (languageCode.StartsWith("fr", StringComparison.OrdinalIgnoreCase));
}
