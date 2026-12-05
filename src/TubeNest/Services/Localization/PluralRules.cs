namespace TubeNest.Services.Localization;

/// <summary>CLDR plural categories, in the order catalogs usually list them.</summary>
public enum PluralCategory
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other,
}

/// <summary>
/// Integer CLDR plural rules for the languages the application plans to ship. The rules only
/// need the cardinal integer case; every result maps to a <c>.Zero</c> … <c>.Other</c> catalog
/// suffix. Unknown rule ids fall back to English, which is the safest single-form behaviour.
/// </summary>
public static class PluralRules
{
    /// <summary>
    /// The categories an integer count can actually select for <paramref name="ruleId"/>.
    /// <c>Other</c> is always included because it is the documented fallback form. The sample
    /// values cover every boundary the rules use, including the 1,000,000 "many" case.
    /// </summary>
    private static readonly int[] SampleCounts =
    {
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 20, 21, 22, 25,
        100, 101, 102, 111, 1_000, 1_000_000, 2_000_000,
    };

    /// <summary>Selects the CLDR category for <paramref name="count"/> in <paramref name="ruleId"/>.</summary>
    public static PluralCategory Select(string? ruleId, int count)
    {
        var n = Math.Abs((long)count);

        return ruleId?.ToLowerInvariant() switch
        {
            "ar" => Arabic(n),
            "ru" or "uk" => Slavic(n),
            "fr" => French(n),
            "it" => Italian(n),
            "es" => Spanish(n),
            "pt" => Portuguese(n),
            "ja" or "zh" or "ko" => PluralCategory.Other,
            _ => English(n),
        };
    }

    /// <summary>
    /// The distinct categories an integer can select for a rule id. Used by the localization
    /// audit so a Japanese, Chinese or Korean catalog only needs the single <c>Other</c> form
    /// that CLDR actually defines for those languages.
    /// </summary>
    public static IReadOnlySet<PluralCategory> Categories(string? ruleId)
    {
        var categories = new HashSet<PluralCategory> { PluralCategory.Other };
        foreach (var count in SampleCounts)
        {
            categories.Add(Select(ruleId, count));
        }

        return categories;
    }

    private static PluralCategory English(long n) =>
        n == 1 ? PluralCategory.One : PluralCategory.Other;

    private static PluralCategory French(long n)
    {
        if (n is 0 or 1)
        {
            return PluralCategory.One;
        }

        return n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    }

    private static PluralCategory Arabic(long n)
    {
        if (n == 0)
        {
            return PluralCategory.Zero;
        }

        if (n == 1)
        {
            return PluralCategory.One;
        }

        if (n == 2)
        {
            return PluralCategory.Two;
        }

        var remainder = n % 100;
        if (remainder is >= 3 and <= 10)
        {
            return PluralCategory.Few;
        }

        return remainder is >= 11 and <= 99 ? PluralCategory.Many : PluralCategory.Other;
    }

    private static PluralCategory Slavic(long n)
    {
        var lastTwo = n % 100;
        var last = n % 10;

        if (last == 1 && lastTwo != 11)
        {
            return PluralCategory.One;
        }

        if (last is >= 2 and <= 4 && lastTwo is < 12 or > 14)
        {
            return PluralCategory.Few;
        }

        if (last == 0 || last is >= 5 and <= 9 || lastTwo is >= 11 and <= 14)
        {
            return PluralCategory.Many;
        }

        return PluralCategory.Other;
    }

    private static PluralCategory Italian(long n)
    {
        if (n == 1)
        {
            return PluralCategory.One;
        }

        // CLDR: many is 1,000,000, 2,000,000…, not zero. Zero is "other" in Italian.
        return n != 0 && n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    }

    private static PluralCategory Spanish(long n)
    {
        if (n == 1)
        {
            return PluralCategory.One;
        }

        // CLDR: many is 1,000,000, 2,000,000…, not zero. Zero is "other" in Spanish.
        return n != 0 && n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    }

    private static PluralCategory Portuguese(long n)
    {
        if (n is 0 or 1)
        {
            return PluralCategory.One;
        }

        return n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    }
}
