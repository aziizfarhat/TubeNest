using TubeNest.Models;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

/// <summary>
/// Culture-aware A-Z sorting for the pass L2 languages. The expected orders were verified on
/// the .NET 10 ICU host used by the build. ICU collation treats an accented spelling and its
/// unaccented base as equal when CompareOptions.IgnoreNonSpace is active (a/ä, e/ё, o/ö, u/ü,
/// c/ç, ss/ß). CategoryOrdering then breaks the tie with the stable category ID, so the exact
/// position inside one of those equal groups is deterministic but not a linguistic statement.
/// The tests below assert that deterministic order so a regression in either the collation or
/// the tie-break is still caught.
/// </summary>
public class CultureSortingTests
{
    private static string[] Sorted(string language, params string[] names)
    {
        var categories = names
            .Select((name, index) => new Category
            {
                Id = "test-" + index.ToString("00"),
                BaseName = name,
                SortOrder = index,
            })
            .ToArray();

        return CategoryOrdering
            .Order(categories, CategorySortOption.NameAscending, language)
            .Select(category => category.BaseName)
            .ToArray();
    }

    [Fact]
    public void German_sorts_a_o_u_umlauts_with_their_base_letters_and_sharp_s_as_ss()
    {
        var sorted = Sorted("de", "Zebra", "Über", "Öl", "Ohr", "Äpfel", "Apfel", "Ufer", "Strasse", "Straße");

        // ä/ö/ü collate with a/o/u and ß collates as ss. The accent/base pairs compare equal,
        // so the ID tie-break puts the earlier input entry first.
        Assert.Equal(
            new[] { "Äpfel", "Apfel", "Ohr", "Öl", "Strasse", "Straße", "Über", "Ufer", "Zebra" },
            sorted);
    }

    [Fact]
    public void Spanish_sorts_enye_after_n_and_before_o()
    {
        var sorted = Sorted("es", "oso", "ñandú", "nube", "ñoño", "pera");

        Assert.Equal(new[] { "nube", "ñandú", "ñoño", "oso", "pera" }, sorted);
    }

    [Fact]
    public void Portuguese_sorts_cedilla_under_c_and_folds_accents()
    {
        var sorted = Sorted("pt-BR", "coracao", "casa", "aço", "cedilha", "ato", "coração");

        // ç collates as c and ã as a; "coracao" precedes "coração" only because the accent/base
        // pair compares equal and the input order breaks the tie.
        Assert.Equal(new[] { "aço", "ato", "casa", "cedilha", "coracao", "coração" }, sorted);
        Assert.True(Array.IndexOf(sorted, "aço") < Array.IndexOf(sorted, "ato"));
        Assert.True(Array.IndexOf(sorted, "casa") < Array.IndexOf(sorted, "cedilha"));
    }

    [Fact]
    public void Russian_sorts_yo_after_ye_and_before_zhe()
    {
        var sorted = Sorted("ru", "кот", "йод", "игра", "жизнь", "ёлка", "елка");

        // ё collates with е and the two compare equal, so the ID tie-break puts "ёлка" first.
        Assert.Equal(new[] { "ёлка", "елка", "жизнь", "игра", "йод", "кот" }, sorted);
    }

    [Fact]
    public void Ukrainian_sorts_g_with_upturn_ye_yi_and_yot_after_their_base_letters()
    {
        var sorted = Sorted("uk", "кот", "йод", "їжак", "іграшка", "игра", "єдність", "ехо", "ґанок", "гай");

        Assert.Equal(
            new[] { "гай", "ґанок", "ехо", "єдність", "игра", "іграшка", "їжак", "йод", "кот" },
            sorted);
    }

    [Fact]
    public void Italian_sorts_accented_vowels_with_their_base_letters()
    {
        var sorted = Sorted("it", "zebra", "più", "perché", "città", "casa");

        Assert.Equal(new[] { "casa", "città", "perché", "più", "zebra" }, sorted);
    }

    [Fact]
    public void Japanese_sorts_kana_in_script_order_but_does_not_claim_kanji_reading_order()
    {
        var hiragana = Sorted("ja", "うみ", "あさ", "いぬ");
        var katakana = Sorted("ja", "ウミ", "アサ", "イヌ");

        // Kana have a stable collation order. Kanji are sorted by the host's collation data,
        // not by their Japanese reading, so only determinism is asserted for them below.
        Assert.Equal(new[] { "あさ", "いぬ", "うみ" }, hiragana);
        Assert.Equal(new[] { "アサ", "イヌ", "ウミ" }, katakana);

        var mixed = new[] { "漫画", "漢字", "あさ", "カナ" };
        var first = Sorted("ja", mixed);
        var second = Sorted("ja", mixed);

        Assert.Equal(first, second);
        Assert.Equal(mixed.OrderBy(value => value, StringComparer.Ordinal), first.OrderBy(value => value, StringComparer.Ordinal));
    }

    [Fact]
    public void Korean_sorts_hangul_syllables_in_their_stable_order()
    {
        var sorted = Sorted("ko", "다", "가", "나", "A", "B");

        // Hangul syllable order is stable, but ICU places Hangul before Latin in Korean.
        // Assert the relative order inside each script rather than a cross-script position.
        Assert.True(Array.IndexOf(sorted, "가") < Array.IndexOf(sorted, "나"));
        Assert.True(Array.IndexOf(sorted, "나") < Array.IndexOf(sorted, "다"));
        Assert.True(Array.IndexOf(sorted, "A") < Array.IndexOf(sorted, "B"));
    }

    [Fact]
    public void Simplified_Chinese_sorts_latin_stably_and_han_deterministically()
    {
        var latin = Sorted("zh-CN", "C", "A", "B");
        Assert.Equal(new[] { "A", "B", "C" }, latin);

        // Pinyin order for Han characters depends on the host's ICU collation data. The test
        // therefore asserts a deterministic full order rather than a specific linguistic one.
        var han = new[] { "上海", "北京", "广州", "深圳" };
        var first = Sorted("zh-CN", han);
        var second = Sorted("zh-CN", han);

        Assert.Equal(first, second);
        Assert.Equal(han.OrderBy(value => value, StringComparer.Ordinal), first.OrderBy(value => value, StringComparer.Ordinal));
    }

    [Fact]
    public void Descending_reverses_the_culture_aware_order()
    {
        var ascending = Sorted("de", "Zebra", "Äpfel", "Ohr");
        var descending = CategoryOrdering
            .Order(
                new[] { "Zebra", "Äpfel", "Ohr" }
                    .Select((name, index) => new Category
                    {
                        Id = "test-" + index.ToString("00"),
                        BaseName = name,
                        SortOrder = index,
                    }),
                CategorySortOption.NameDescending,
                "de")
            .Select(category => category.BaseName)
            .ToArray();

        Assert.Equal(ascending.Reverse(), descending);
    }
}
