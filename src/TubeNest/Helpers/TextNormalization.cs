using System.Globalization;
using System.Text;

namespace TubeNest.Helpers;

/// <summary>
/// Script-aware text normalization shared by search, the category picker and the YouTube
/// duplicate check.
/// </summary>
/// <remarks>
/// Diacritics are only removed when they decorate a Latin base letter, because accent folding
/// is a Latin-script convenience. Arabic harakat (tashkeel) are always removed, since they are
/// optional vocalization. Marks that change the identity of a character in other scripts are
/// preserved: Japanese dakuten/handakuten (が vs か), Cyrillic breve and diaeresis
/// (й, ё, ї) and Hangul jamo must survive normalization.
///
/// Width folding is intentionally limited to the NFKC compatibility forms that only change
/// presentation: full-width ASCII letters, digits and punctuation (U+FF01–U+FF5E) and the
/// ideographic space. Half-width katakana are left alone, and no kana, Han or Hangul character
/// is ever converted to another script. Simplified and Traditional Chinese therefore remain
/// distinct; only the width of a character is folded.
/// </remarks>
public static class TextNormalization
{
    /// <summary>
    /// Removes Latin accents and Arabic harakat while preserving the original casing and every
    /// other combining mark. Used by the YouTube duplicate check when retrying a handle.
    /// </summary>
    public static string StripDiacritics(string? value) => Transform(value, lowercase: false);

    /// <summary>
    /// Trims, drops a leading <c>@</c>, lower-cases and strips Latin accents and Arabic harakat.
    /// Used to compare handles, URLs and API names.
    /// </summary>
    public static string NormalizeForComparison(string? value) =>
        // Fold width before trimming the leading mark so a full-width "@" in a pasted URL
        // resolves to the same handle as its ASCII form.
        Transform(value, lowercase: true).Trim().TrimStart('@');

    /// <summary>
    /// Lower-cases, strips Latin accents and Arabic harakat, folds Latin ligatures and collapses
    /// whitespace. Used by channel search, the category picker and the sort keys.
    /// </summary>
    public static string NormalizeForSearch(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = FoldLigatures(Transform(value, lowercase: true));
        return string.Join(
            ' ',
            normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static string Transform(string? value, bool lowercase)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Decompose first so an accented Latin letter becomes a base letter plus a combining
        // mark, then decide per mark whether the script wants it kept.
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var baseCharacter = '\0';
        var hasBase = false;

        foreach (var character in decomposed)
        {
            if (IsCombiningMark(character))
            {
                if (ShouldStripMark(character, hasBase ? baseCharacter : '\0'))
                {
                    continue;
                }

                builder.Append(character);
                continue;
            }

            // Fold presentation-only width forms before casing. This makes a full-width
            // "ＡＢＣ１２３" query match the ASCII spelling, while half-width katakana keep
            // their identity and are never converted to full-width kana.
            var folded = FoldWidth(character);
            builder.Append(lowercase ? char.ToLowerInvariant(folded) : folded);
            baseCharacter = folded;
            hasBase = true;
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool ShouldStripMark(char mark, char baseCharacter)
    {
        if (IsArabicMark(mark))
        {
            return true;
        }

        // Accent folding is a Latin-script convenience only. Cyrillic й/ё/ї, Japanese
        // dakuten and Hangul keep their marks because they are part of the letter.
        return CharUnicodeInfo.GetUnicodeCategory(mark) == UnicodeCategory.NonSpacingMark &&
               IsLatinLetter(baseCharacter);
    }

    private static bool IsCombiningMark(char character) =>
        CharUnicodeInfo.GetUnicodeCategory(character) is
            UnicodeCategory.NonSpacingMark or
            UnicodeCategory.SpacingCombiningMark or
            UnicodeCategory.EnclosingMark;

    private static bool IsArabicMark(char character) =>
        character is >= '\u064B' and <= '\u0652' || // tanween, harakat, shadda, sukun
        character is >= '\u0656' and <= '\u065F' || // Quranic and extended marks
        character is '\u0670' ||                      // superscript alef
        character is >= '\u06D6' and <= '\u06DC' ||  // Quranic annotation signs
        character is >= '\u06DF' and <= '\u06E4' ||
        character is >= '\u06E7' and <= '\u06E8' ||
        character is >= '\u06EA' and <= '\u06ED';

    private static bool IsLatinLetter(char character)
    {
        if (character is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
        {
            return true;
        }

        if (character is >= '\u00C0' and <= '\u024F' && character is not '\u00D7' and not '\u00F7')
        {
            return true;
        }

        return character is >= '\u1E00' and <= '\u1EFF' ||
               character is >= '\u2C60' and <= '\u2C7F' ||
               character is >= '\uA720' and <= '\uA7FF' ||
               character is >= '\uAB30' and <= '\uAB6F';
    }

    private static char FoldWidth(char character) => character switch
    {
        '\u3000' => ' ',
        >= '\uFF01' and <= '\uFF5E' => (char)(character - 0xFEE0),
        _ => character,
    };

    private static string FoldLigatures(string value) => value
        .Replace("œ", "oe", StringComparison.Ordinal)
        .Replace("æ", "ae", StringComparison.Ordinal)
        .Replace("ø", "o", StringComparison.Ordinal)
        .Replace("ß", "ss", StringComparison.Ordinal);
}
