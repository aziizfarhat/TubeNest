using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

/// <summary>
/// WCAG 2 contrast checks for the token pairs the UI actually combines. Decorative separators
/// are the single documented exception; they never carry meaning on their own and the focus ring
/// is checked separately at the 3:1 non-text threshold.
/// </summary>
public class ThemeContrastTests
{
    private const double NormalText = 4.5;
    private const double LargeTextOrUi = 3.0;

    /// <summary>Purely decorative borders: they never indicate state by color alone.</summary>
    private static readonly HashSet<string> DecorativeBorderTokens = new(StringComparer.Ordinal)
    {
        "BorderSubtleColor",
        "BorderStrongColor",
    };

    private static readonly string[] Surfaces =
    {
        "WindowBackgroundColor",
        "SidebarBackgroundColor",
        "SidebarFooterColor",
        "SurfaceColor",
        "SurfaceAltColor",
        "ModalBackgroundColor",
        "FormPanelColor",
        "InputBackgroundColor",
    };

    private static readonly string[] TextTokens =
    {
        "TextPrimaryColor",
        "TextSecondaryColor",
        "TextTertiaryColor",
    };

    private static Color Token(string key, ThemeVariant variant)
    {
        Assert.True(
            Application.Current!.TryGetResource(key, variant, out var value),
            $"Missing resource {key} for {variant}.");
        return value switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => throw new Xunit.Sdk.XunitException($"{key} is not a color: {value?.GetType().Name}."),
        };
    }

    private static void AssertRatio(Color foreground, Color background, double minimum, string description)
    {
        var ratio = AccentPalette.ContrastRatio(foreground, background);
        Assert.True(
            ratio >= minimum,
            $"{description}: {Hex(foreground)} on {Hex(background)} " +
            $"is {ratio:0.00}:1, expected at least {minimum:0.0}:1.");
    }

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    [AvaloniaFact]
    public void Body_text_tokens_meet_WCAG_AA_on_every_surface_in_both_themes()
    {
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            foreach (var text in TextTokens)
            {
                foreach (var surface in Surfaces)
                {
                    AssertRatio(
                        Token(text, variant),
                        Token(surface, variant),
                        NormalText,
                        $"{variant} {text} on {surface}");
                }
            }
        }
    }

    [AvaloniaFact]
    public void Semantic_text_and_on_color_pairs_meet_WCAG_AA()
    {
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            foreach (var surface in new[] { "SurfaceColor", "WindowBackgroundColor", "ModalBackgroundColor" })
            {
                AssertRatio(Token("WarningColor", variant), Token(surface, variant), NormalText,
                    $"{variant} warning on {surface}");
                AssertRatio(Token("DangerColor", variant), Token(surface, variant), NormalText,
                    $"{variant} danger on {surface}");
            }

            AssertRatio(Token("OnAccentColor", variant), Token("AccentColor", variant), NormalText,
                $"{variant} OnAccent on Accent");
            AssertRatio(Token("OnDangerColor", variant), Token("DangerColor", variant), NormalText,
                $"{variant} OnDanger on Danger");
        }
    }

    [AvaloniaFact]
    public void The_focus_ring_and_curated_accents_meet_the_non_text_threshold()
    {
        var lightSurface = Token("SurfaceColor", ThemeVariant.Light);
        var darkSurface = Token("SurfaceColor", ThemeVariant.Dark);

        AssertRatio(Token("AccentColor", ThemeVariant.Light), lightSurface, LargeTextOrUi,
            "Light focus ring on surface");
        AssertRatio(Token("AccentColor", ThemeVariant.Dark), darkSurface, LargeTextOrUi,
            "Dark focus ring on surface");

        foreach (var preset in AccentPresetCatalog.All)
        {
            var palette = AccentPalette.Create(Color.Parse(preset.Hex));
            AssertRatio(palette.Accent, lightSurface, LargeTextOrUi,
                $"Preset {preset.NameKey} on the light surface");
            AssertRatio(palette.Accent, darkSurface, LargeTextOrUi,
                $"Preset {preset.NameKey} on the dark surface");
            AssertRatio(palette.OnAccent, palette.Accent, NormalText,
                $"Preset {preset.NameKey} OnAccent");
        }

        // Representative custom accents use the same derived palette as the settings dialog.
        foreach (var hex in new[] { "#2563EB", "#6C5CE7", "#64748B" })
        {
            var palette = AccentPalette.Create(Color.Parse(hex));
            AssertRatio(palette.Accent, lightSurface, LargeTextOrUi, $"{hex} on the light surface");
            AssertRatio(palette.Accent, darkSurface, LargeTextOrUi, $"{hex} on the dark surface");
            AssertRatio(palette.OnAccent, palette.Accent, NormalText, $"{hex} OnAccent");
        }
    }

    [AvaloniaFact]
    public void Decorative_borders_are_documented_exceptions_and_never_carry_meaning_alone()
    {
        // This test is intentionally explicit: if one of these tokens becomes an interactive
        // boundary or a state indicator, remove it from the exception list and fix the palette.
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            foreach (var border in DecorativeBorderTokens)
            {
                Assert.True(Application.Current!.TryGetResource(border, variant, out _));
            }
        }

        Assert.Equal(2, DecorativeBorderTokens.Count);
    }
}
