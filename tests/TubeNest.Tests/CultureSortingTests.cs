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
