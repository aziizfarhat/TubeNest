using Avalonia.Media;

namespace TubeNest.Services.Themes;

/// <summary>
/// A full accent palette derived from one base color: hover/pressed states for both themes,
/// a low-contrast tint for selected surfaces, and a readable foreground for text placed
/// directly on the accent.
/// </summary>
/// <remarks>
/// The hover and pressed variants move in opposite directions in light and dark themes so the
/// control reacts consistently: darker on a light surface, lighter on a dark surface. The
/// foreground is chosen by comparing real WCAG contrast ratios, never by a fixed assumption
/// that accents are dark.
/// </remarks>
public sealed record AccentPalette(
    Color Accent,
    Color HoverLight,
    Color PressedLight,
    Color SubtleLight,
    Color HoverDark,
    Color PressedDark,
    Color SubtleDark,
    Color OnAccent)
{
    /// <summary>Readable foreground used on a light accent.</summary>
    public static Color DarkForeground { get; } = Color.FromRgb(14, 16, 21);

    /// <summary>Readable foreground used on a dark accent.</summary>
    public static Color LightForeground { get; } = Color.FromRgb(255, 255, 255);

    /// <summary>Derives every accent token from <paramref name="accent"/>.</summary>
    public static AccentPalette Create(Color accent)
    {
        return new AccentPalette(
            Accent: accent,
            HoverLight: AdjustLightness(accent, -0.05),
            PressedLight: AdjustLightness(accent, -0.10),
            SubtleLight: Blend(accent, Color.FromRgb(255, 255, 255), 0.12),
            HoverDark: AdjustLightness(accent, 0.06),
            PressedDark: AdjustLightness(accent, -0.05),
            SubtleDark: Blend(accent, Color.FromRgb(14, 16, 21), 0.20),
            OnAccent: ChooseForeground(accent));
    }

    /// <summary>
    /// Picks the higher-contrast of the two theme foregrounds. Pure black and white are not
    /// used because they would break the softer palette used by the rest of the shell.
    /// </summary>
    public static Color ChooseForeground(Color background)
    {
        var lightContrast = ContrastRatio(background, LightForeground);
        var darkContrast = ContrastRatio(background, DarkForeground);
        return lightContrast >= darkContrast ? LightForeground : DarkForeground;
    }

    /// <summary>WCAG 2 relative luminance of an opaque color.</summary>
    public static double RelativeLuminance(Color color) =>
        (0.2126 * Linearize(color.R)) + (0.7152 * Linearize(color.G)) + (0.0722 * Linearize(color.B));

    /// <summary>WCAG 2 contrast ratio, between 1 and 21.</summary>
    public static double ContrastRatio(Color first, Color second)
    {
        var a = RelativeLuminance(first);
        var b = RelativeLuminance(second);
        var lighter = Math.Max(a, b);
        var darker = Math.Min(a, b);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>Moves a color toward or away from white in HSL lightness space.</summary>
    public static Color AdjustLightness(Color color, double delta)
    {
        var (hue, saturation, lightness) = ToHsl(color);
        return FromHsl(hue, saturation, Math.Clamp(lightness + delta, 0, 1));
    }

    /// <summary>Mixes <paramref name="foreground"/> into <paramref name="background"/>.</summary>
    public static Color Blend(Color foreground, Color background, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromRgb(
            Mix(foreground.R, background.R, amount),
            Mix(foreground.G, background.G, amount),
            Mix(foreground.B, background.B, amount));
    }

    private static byte Mix(byte foreground, byte background, double amount) =>
        (byte)Math.Round((foreground * amount) + (background * (1 - amount)));

    private static double Linearize(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045
            ? value / 12.92
            : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        var red = color.R / 255.0;
        var green = color.G / 255.0;
        var blue = color.B / 255.0;

        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var lightness = (max + min) / 2;
        var delta = max - min;

        if (delta == 0)
        {
            return (0, 0, lightness);
        }

        var saturation = delta / (1 - Math.Abs((2 * lightness) - 1));
        double hue;
        if (max == red)
        {
            hue = ((green - blue) / delta) % 6;
        }
        else if (max == green)
        {
            hue = ((blue - red) / delta) + 2;
        }
        else
        {
            hue = ((red - green) / delta) + 4;
        }

        hue *= 60;
        if (hue < 0)
        {
            hue += 360;
        }

        return (hue, saturation, lightness);
    }

    private static Color FromHsl(double hue, double saturation, double lightness)
    {
        var chroma = (1 - Math.Abs((2 * lightness) - 1)) * saturation;
        var sector = hue / 60;
        var x = chroma * (1 - Math.Abs((sector % 2) - 1));

        var (red, green, blue) = sector switch
        {
            < 1 => (chroma, x, 0.0),
            < 2 => (x, chroma, 0.0),
            < 3 => (0.0, chroma, x),
            < 4 => (0.0, x, chroma),
            < 5 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        var match = lightness - (chroma / 2);
        return Color.FromRgb(
            Byte(red + match),
            Byte(green + match),
            Byte(blue + match));
    }

    private static byte Byte(double value) =>
        (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}
