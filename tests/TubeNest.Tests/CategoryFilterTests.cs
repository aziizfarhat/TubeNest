using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// The category picker filters localized names while typing. Matching must ignore case and
/// accents so "education" finds "Éducation" on a French or English keyboard.
/// </summary>
public class CategoryFilterTests
{
    private static readonly ChannelCategoryOption[] Options =
    {
        new(null, "Uncategorized"),
        new("science", "Science"),
        new("education", "Éducation"),
        new("film", "Cinéma"),
        new("games", "Jeux vidéo"),
    };

    [Fact]
    public void An_empty_query_keeps_every_option_in_order()
    {
        Assert.Equal(Options, CategoryFilter.Filter(Options, null));
        Assert.Equal(Options, CategoryFilter.Filter(Options, string.Empty));
        Assert.Equal(Options, CategoryFilter.Filter(Options, "   "));
    }

    [Theory]
    [InlineData("sci", "Science")]
    [InlineData("SCI", "Science")]
    [InlineData("ence", "Science")]
    [InlineData("educ", "Éducation")]
    [InlineData("ÉDUC", "Éducation")]
    [InlineData("education", "Éducation")]
    [InlineData("cinema", "Cinéma")]
    [InlineData("jeux video", "Jeux vidéo")]
    public void Matching_ignores_case_and_accents(string query, string expectedName)
    {
        var matches = CategoryFilter.Filter(Options, query);

        Assert.Equal(new[] { expectedName }, matches.Select(option => option.Name));
    }

    [Fact]
    public void Uncategorized_is_filterable_like_any_other_option()
    {
        var matches = CategoryFilter.Filter(Options, "uncat");

        Assert.Single(matches);
        Assert.Null(matches[0].Id);
    }

    [Fact]
    public void An_unknown_query_returns_no_option()
    {
        Assert.Empty(CategoryFilter.Filter(Options, "astronomy"));
    }

    [Theory]
    [InlineData("Science", "sci", true)]
    [InlineData("Éducation", "education", true)]
    [InlineData("Jeux vidéo", "video", true)]
    [InlineData("Science", "film", false)]
    [InlineData(null, "", true)]
    public void Matches_reports_whether_one_name_matches(string? name, string query, bool expected)
    {
        Assert.Equal(expected, CategoryFilter.Matches(name, query));
    }
}
