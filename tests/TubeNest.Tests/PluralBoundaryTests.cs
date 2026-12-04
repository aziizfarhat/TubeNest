using TubeNest.Services.Localization;

namespace TubeNest.Tests;

/// <summary>
/// Boundary coverage for the six languages added in pass L2. The integer values are the ones
/// where Slavic, Romance and Germanic CLDR rules diverge; 1,000,000 exercises the "many"
/// category of Italian, Spanish, Portuguese and French.
/// </summary>
public class PluralBoundaryTests
{
    private static readonly int[] Boundaries =
    {
        0, 1, 2, 3, 5, 11, 12, 14, 21, 22, 25, 100, 101, 102, 111, 1_000_000,
    };

    public static TheoryData<string, int, PluralCategory> Cases()
    {
        var data = new TheoryData<string, int, PluralCategory>();

        foreach (var count in Boundaries)
        {
            data.Add("de", count, count == 1 ? PluralCategory.One : PluralCategory.Other);

            data.Add("it", count, count == 1
                ? PluralCategory.One
                : count != 0 && count % 1_000_000 == 0
                    ? PluralCategory.Many
                    : PluralCategory.Other);

            data.Add("es", count, count == 1
                ? PluralCategory.One
                : count != 0 && count % 1_000_000 == 0
                    ? PluralCategory.Many
                    : PluralCategory.Other);

            data.Add("pt", count, count is 0 or 1
                ? PluralCategory.One
                : count % 1_000_000 == 0
                    ? PluralCategory.Many
                    : PluralCategory.Other);

            var slavic = count % 100 is >= 11 and <= 14
                ? PluralCategory.Many
                : count % 10 == 1
                    ? PluralCategory.One
                    : count % 10 is >= 2 and <= 4
                        ? PluralCategory.Few
                        : PluralCategory.Many;

            data.Add("ru", count, slavic);
            data.Add("uk", count, slavic);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void New_languages_select_the_cldr_category_at_every_boundary(
        string language,
        int count,
        PluralCategory expected) =>
        Assert.Equal(expected, PluralRules.Select(language, count));

    [Fact]
    public void Zero_is_other_in_italian_and_spanish_but_one_in_portuguese()
    {
        Assert.Equal(PluralCategory.Other, PluralRules.Select("it", 0));
        Assert.Equal(PluralCategory.Other, PluralRules.Select("es", 0));
        Assert.Equal(PluralCategory.One, PluralRules.Select("pt", 0));
        Assert.Equal(PluralCategory.Many, PluralRules.Select("it", 1_000_000));
        Assert.Equal(PluralCategory.Many, PluralRules.Select("es", 1_000_000));
        Assert.Equal(PluralCategory.Many, PluralRules.Select("pt", 1_000_000));
    }
}
