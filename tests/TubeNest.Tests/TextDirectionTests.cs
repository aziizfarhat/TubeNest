using Avalonia.Media;
using TubeNest.Helpers;

namespace TubeNest.Tests;

/// <summary>
/// Direction detection for mixed-language libraries: channel names and handles can be Latin,
/// Arabic or Hebrew, and a right-to-left string must be laid out right-to-left even when the
/// rest of the interface stays left-to-right.
/// </summary>
public class TextDirectionTests
{
    [Theory]
    [InlineData("Deep Field Studios")]
    [InlineData("Astro Fécond")]
    [InlineData("Lama Faché")]
    [InlineData("gabby16bit")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234")]
    [InlineData("!!!")]
    [InlineData(null)]
    public void Left_to_right_text_is_detected(string? text)
    {
        Assert.False(TextDirection.IsRightToLeft(text));
        Assert.Equal(FlowDirection.LeftToRight, TextDirection.FlowDirectionFor(text));
    }

    [Theory]
    [InlineData("قرية الجدة")]
    [InlineData("قناة الأخبار")]
    [InlineData("@قريةالجدة")]
    [InlineData("ערוץ חדשות")]
    [InlineData("مرحبا بالعالم")]
    public void Right_to_left_text_is_detected(string text)
    {
        Assert.True(TextDirection.IsRightToLeft(text));
        Assert.Equal(FlowDirection.RightToLeft, TextDirection.FlowDirectionFor(text));
    }

    [Theory]
    [InlineData("  - مرحبا")]
    [InlineData("123 مرحبا")]
    [InlineData("!? مرحبا")]
    [InlineData("#مرحبا")]
    [InlineData("😀 مرحبا")]
    public void Leading_neutral_characters_do_not_hide_right_to_left_text(string text)
    {
        Assert.True(TextDirection.IsRightToLeft(text));
    }

    [Theory]
    [InlineData("مرحبا Deep Field")]
    [InlineData("مرحبا 123")]
    [InlineData("עברית English")]
    public void The_first_strong_character_decides_for_mixed_text(string text)
    {
        Assert.True(TextDirection.IsRightToLeft(text));
    }

    [Theory]
    [InlineData("Deep Field مرحبا")]
    [InlineData("English עברית")]
    public void Latin_first_mixed_text_stays_left_to_right(string text)
    {
        Assert.False(TextDirection.IsRightToLeft(text));
    }

    [Fact]
    public void Digits_alone_keep_the_left_to_right_default()
    {
        Assert.False(TextDirection.IsRightToLeft("2026"));
    }

    [Fact]
    public void Isolation_uses_the_first_strong_direction_and_closes_the_run()
    {
        var latin = TextDirection.Isolate("Deep Field");
        Assert.Equal('\u2066', latin[0]);
        Assert.Equal('\u2069', latin[^1]);
        Assert.Equal("Deep Field", latin[1..^1]);

        var arabic = TextDirection.Isolate("قرية الجدة");
        Assert.Equal('\u2067', arabic[0]);
        Assert.Equal('\u2069', arabic[^1]);
        Assert.Equal("قرية الجدة", arabic[1..^1]);
        Assert.Equal(string.Empty, TextDirection.Isolate(null));
        Assert.Equal(string.Empty, TextDirection.Isolate(string.Empty));
    }
}
