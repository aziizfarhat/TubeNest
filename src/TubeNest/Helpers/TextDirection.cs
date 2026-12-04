using System.Text;
using Avalonia.Media;

namespace TubeNest.Helpers;

/// <summary>
/// Chooses a text direction for user-supplied names, handles and descriptions. The interface is
/// left-to-right, but a channel called <c>قرية الجدة</c> must still read right-to-left. The first
/// strongly directional letter decides, which is the same first-strong rule browsers use for
/// <c>dir="auto"</c>: leading spaces, punctuation, emoji and digits are ignored.
/// </summary>
public static class TextDirection
{
    /// <summary>True when the first strong letter is Arabic, Hebrew or another RTL script.</summary>
    public static bool IsRightToLeft(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (var rune in text.EnumerateRunes())
        {
            if (!IsLetter(rune))
            {
                continue;
            }

            return IsRightToLeftLetter(rune.Value);
        }

        // No letters at all (digits, punctuation only): keep the interface default.
        return false;
    }

    /// <summary>The Avalonia direction matching the text, for direct binding.</summary>
    public static FlowDirection FlowDirectionFor(string? text) =>
        IsRightToLeft(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>
    /// Wraps dynamic text in a Unicode directional isolate (LRI/RLI … PDI) chosen by its first
    /// strong letter. Concatenated labels such as "name, category …" then keep their separators
    /// in the surrounding paragraph direction instead of migrating across a script boundary.
    /// </summary>
    public static string Isolate(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var open = IsRightToLeft(text) ? '\u2067' : '\u2066';
        return string.Concat(open, text, '\u2069');
    }

    private static bool IsLetter(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is
            System.Globalization.UnicodeCategory.UppercaseLetter or
            System.Globalization.UnicodeCategory.LowercaseLetter or
            System.Globalization.UnicodeCategory.TitlecaseLetter or
            System.Globalization.UnicodeCategory.ModifierLetter or
            System.Globalization.UnicodeCategory.OtherLetter;

    /// <summary>
    /// Strong RTL letter blocks. Covers Arabic, Hebrew and the neighbouring RTL scripts, plus
    /// their presentation forms, so decomposed or presentation-form input is still detected.
    /// </summary>
    private static bool IsRightToLeftLetter(int codePoint) =>
        codePoint is >= 0x0590 and <= 0x05FF or   // Hebrew
            >= 0x0600 and <= 0x06FF or            // Arabic
            >= 0x0700 and <= 0x074F or            // Syriac
            >= 0x0750 and <= 0x077F or            // Arabic Supplement
            >= 0x0780 and <= 0x07BF or            // Thaana
            >= 0x07C0 and <= 0x07FF or            // NKo
            >= 0x0800 and <= 0x083F or            // Samaritan
            >= 0x0840 and <= 0x085F or            // Mandaic
            >= 0x0860 and <= 0x086F or            // Syriac Supplement
            >= 0x0870 and <= 0x089F or            // Arabic Extended-B
            >= 0x08A0 and <= 0x08FF or            // Arabic Extended-A
            >= 0xFB1D and <= 0xFB4F or            // Hebrew presentation forms
            >= 0xFB50 and <= 0xFDFF or            // Arabic presentation forms A
            >= 0xFE70 and <= 0xFEFF or            // Arabic presentation forms B
            >= 0x10D00 and <= 0x10D3F or          // Hanifi Rohingya
            >= 0x10E80 and <= 0x10EBF or          // Yezidi
            >= 0x10F30 and <= 0x10F6F or          // Sogdian
            >= 0x1E900 and <= 0x1E95F or          // Adlam
            >= 0x1EE00 and <= 0x1EEFF;            // Arabic mathematical symbols
}
