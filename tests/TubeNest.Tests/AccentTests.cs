using Avalonia.Media;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class AccentTests
{
    [Theory]
    [InlineData("#6C5CE7")]
    [InlineData("#6c5ce7")]
    [InlineData("  #2563EB  ")]
    public void Valid_hex_values_are_accepted(string value)
    {
        Assert.True(AccentColorParser.TryParse(value, out var color));
        Assert.Equal("#" + value.Trim().TrimStart('#').ToUpperInvariant(), AccentColorParser.ToHex(color));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("6C5CE7")]
    [InlineData("#6C5CE")]
    [InlineData("#6C5CE77")]
    [InlineData("#GGGGGG")]
    [InlineData("#6C5CE7FF")]
    [InlineData("red")]
    public void Invalid_hex_values_are_rejected(string? value)
    {
        Assert.False(AccentColorParser.TryParse(value, out _));
    }

    [Fact]
    public void Formatting_normalizes_to_uppercase_without_alpha()
    {
        AccentColorParser.TryParse("#0d9488", out var color);

        Assert.Equal("#0D9488", AccentColorParser.ToHex(color));
    }

    [Theory]
    [InlineData("#FFFFFF", 14, 16, 21)]
    [InlineData("#000000", 255, 255, 255)]
    [InlineData("#6C5CE7", 255, 255, 255)]
    [InlineData("#808080", 14, 16, 21)]
    public void On_accent_foreground_is_the_higher_contrast_choice(
        string accent,
        byte expectedRed,
        byte expectedGreen,
        byte expectedBlue)
    {
        AccentColorParser.TryParse(accent, out var color);
        var palette = AccentPalette.Create(color);

        Assert.Equal(Color.FromRgb(expectedRed, expectedGreen, expectedBlue), palette.OnAccent);
        Assert.True(
            AccentPalette.ContrastRatio(palette.Accent, palette.OnAccent) >=
            AccentPalette.ContrastRatio(
                palette.Accent,
                palette.OnAccent == AccentPalette.LightForeground
                    ? AccentPalette.DarkForeground
                    : AccentPalette.LightForeground));
    }

    [Fact]
    public void Hover_and_pressed_move_in_the_direction_of_each_theme()
    {
        AccentColorParser.TryParse("#6C5CE7", out var color);
        var palette = AccentPalette.Create(color);
        var luminance = AccentPalette.RelativeLuminance(color);

        Assert.True(AccentPalette.RelativeLuminance(palette.HoverLight) < luminance);
        Assert.True(AccentPalette.RelativeLuminance(palette.PressedLight) < AccentPalette.RelativeLuminance(palette.HoverLight));
        Assert.True(AccentPalette.RelativeLuminance(palette.HoverDark) > luminance);
        Assert.True(AccentPalette.RelativeLuminance(palette.SubtleLight) > luminance);
        Assert.True(AccentPalette.RelativeLuminance(palette.SubtleDark) < luminance);
    }

    [Fact]
    public void Contrast_ratio_is_symmetric_and_bounded_by_the_expected_range()
    {
        Assert.Equal(
            AccentPalette.ContrastRatio(AccentPalette.LightForeground, AccentPalette.DarkForeground),
            AccentPalette.ContrastRatio(AccentPalette.DarkForeground, AccentPalette.LightForeground),
            precision: 10);

        var ratio = AccentPalette.ContrastRatio(AccentPalette.LightForeground, AccentPalette.DarkForeground);
        Assert.InRange(ratio, 1, 21);
    }

    [Fact]
    public void Presets_are_unique_valid_colors_with_distinct_names()
    {
        Assert.NotEmpty(AccentPresetCatalog.All);

        foreach (var preset in AccentPresetCatalog.All)
        {
            Assert.True(AccentColorParser.TryParse(preset.Hex, out _), preset.Hex);
            Assert.False(string.IsNullOrWhiteSpace(preset.NameKey));
        }

        Assert.Equal(
            AccentPresetCatalog.All.Count,
            AccentPresetCatalog.All.Select(preset => preset.Hex).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(
            AccentPresetCatalog.All.Count,
            AccentPresetCatalog.All.Select(preset => preset.NameKey).Distinct(StringComparer.Ordinal).Count());
    }
}