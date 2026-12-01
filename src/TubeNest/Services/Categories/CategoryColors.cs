namespace TubeNest.Services.Categories;

/// <summary>
/// Validates and normalizes category colors. A color is stored as <c>#RRGGBB</c>, which is the
/// same shape already used by <c>settings.json</c> for the accent color.
/// </summary>
public static class CategoryColors
{
    /// <summary>Preset swatches offered by the category editor.</summary>
    public static IReadOnlyList<string> Palette { get; } = new[]
    {
        "#6C5CE7",
        "#4C6EF5",
        "#2E86AB",
        "#12B886",
        "#2A9D8F",
        "#F2A541",
        "#E4572E",
        "#D6336C",
        "#E64980",
        "#9C36B5",
        "#7048E8",
        "#495057",
        "#0B7285",
        "#5C940D",
        "#F08C00",
        "#C92A2A",
        "#A61E4D",
        "#364FC7",
        "#862E9C",
        "#5F3DC4",
    };

    /// <summary>Returns the normalized color, or <c>null</c> when the value is absent or invalid.</summary>
    public static string? Normalize(string? value) =>
        TryNormalize(value, out var normalized) ? normalized : null;

    /// <summary>Trims and upper-cases a valid <c>#RRGGBB</c> value.</summary>
    public static bool TryNormalize(string? value, out string? normalized)
    {
        normalized = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.Length != 7 || trimmed[0] != '#')
        {
            return false;
        }

        for (var index = 1; index < trimmed.Length; index++)
        {
            if (!char.IsAsciiHexDigit(trimmed[index]))
            {
                return false;
            }
        }

        normalized = trimmed.ToUpperInvariant();
        return true;
    }
}
