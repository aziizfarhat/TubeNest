using System.Globalization;
using Avalonia.Media;

namespace TubeNest.Services.Themes;

/// <summary>
/// Parses and formats accent colors. Only the stored <c>#RRGGBB</c> form is accepted, so a
/// hand-edited settings file and the accent field validate exactly the same values.
/// </summary>
public static class AccentColorParser
{
    /// <summary>Suggested format shown in the settings hint.</summary>
    public const string Format = "#RRGGBB";

    /// <summary>Number of characters in a valid accent string, including the leading '#'.</summary>
    public const int Length = 7;

    /// <summary>Parses <c>#RRGGBB</c> (case-insensitive). Surrounding whitespace is ignored.</summary>
    public static bool TryParse(string? value, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.Length != Length || trimmed[0] != '#')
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

        color = Color.FromRgb(
            byte.Parse(trimmed.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(trimmed.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(trimmed.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return true;
    }

    /// <summary>Formats an opaque color as the canonical uppercase <c>#RRGGBB</c>.</summary>
    public static string ToHex(Color color) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"#{color.R:X2}{color.G:X2}{color.B:X2}");
}
