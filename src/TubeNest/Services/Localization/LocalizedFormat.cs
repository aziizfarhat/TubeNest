using System.Globalization;

namespace TubeNest.Services.Localization;

/// <summary>
/// Formats localized strings with the culture of the interface language, not the operating
/// system culture. A French interface therefore uses French number separators even when the
/// computer runs an English system.
/// </summary>
public static class LocalizedFormat
{
    /// <summary>Culture matching <paramref name="languageCode"/>, or the invariant culture.</summary>
    public static CultureInfo CultureFor(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return CultureInfo.InvariantCulture;
        }

        try
        {
            return CultureInfo.GetCultureInfo(languageCode);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    /// <summary>Resolves <paramref name="key"/> and applies <paramref name="arguments"/>.</summary>
    public static string Format(ILocalizationService localization, string key, params object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(localization);

        return string.Format(
            CultureFor(localization.CurrentLanguage),
            localization.Get(key),
            arguments);
    }

    /// <summary>Resolves the CLDR variant of a counted string and formats it.</summary>
    public static string FormatCounted(ILocalizationService localization, string keyBase, int count)
    {
        ArgumentNullException.ThrowIfNull(localization);

        return string.Format(
            CultureFor(localization.CurrentLanguage),
            localization.GetCounted(keyBase, count),
            count);
    }
}
