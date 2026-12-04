using TubeNest.Services.Categories;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

public class BuiltInCategoriesTests
{
    /// <summary>
    /// The appended built-ins, in shipping order. Their IDs are a stable contract: channels
    /// reference categories by ID only, so neither the ID nor the order may ever change.
    /// </summary>
    public static readonly (string Id, string English, string French, string Icon)[] ExpectedNewBuiltIns =
    {
        (BuiltInCategories.TravelId, "Travel", "Voyages", "plane"),
        (BuiltInCategories.MoviesSeriesId, "Movies & Series", "Films et séries", "clapper"),
        (BuiltInCategories.DesignId, "Design", "Design", "pen"),
        (BuiltInCategories.MythologyId, "Mythology", "Mythologie", "temple"),
        (BuiltInCategories.ThrillerCrimeId, "Thriller & Crime", "Thriller et crime", "magnifier"),
        (BuiltInCategories.BooksStoriesId, "Books & Stories", "Livres et histoires", "bookmark"),
        (BuiltInCategories.AsmrId, "ASMR", "ASMR", "wave"),
        (BuiltInCategories.VlogsId, "Vlogs", "Vlogs", "camera"),
        (BuiltInCategories.AnimatedBackgroundsId, "Animated Backgrounds", "Fonds animés", "image"),
        (BuiltInCategories.PodcastsId, "Podcasts", "Podcasts", "microphone"),
        (BuiltInCategories.ArtsId, "Arts", "Arts", "palette"),
        (BuiltInCategories.MagicTricksId, "Magic & Tricks", "Magie et tours", "wand"),
        (BuiltInCategories.AudiobooksId, "Audiobooks", "Livres audio", "headphones"),
        (BuiltInCategories.PcConsolesId, "PC & Consoles", "PC et consoles", "monitor"),
        (BuiltInCategories.RestorationRepairId, "Restoration & Repair", "Restauration et réparation", "wrench"),
    };

    [Fact]
    public void Provides_the_thirty_five_built_in_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal(35, categories.Count);
        Assert.All(categories, category => Assert.True(category.IsBuiltIn));
    }

    [Fact]
    public void Cooking_and_tutorials_have_stable_ids_and_localized_names()
    {
        var categories = BuiltInCategories.Create();

        var cooking = categories.Single(category => category.Id == BuiltInCategories.CookingId);
        Assert.Equal("Cooking", cooking.GetDisplayName("en"));
        Assert.Equal("Cuisine", cooking.GetDisplayName("fr"));
        Assert.Equal("pot", cooking.Icon);

        var tutorials = categories.Single(category => category.Id == BuiltInCategories.TutorialsId);
        Assert.Equal("Tutorials", tutorials.GetDisplayName("en"));
        Assert.Equal("Tutoriels", tutorials.GetDisplayName("fr"));
        Assert.Equal("graduation", tutorials.Icon);
    }

    [Fact]
    public void The_new_built_ins_have_stable_ids_and_localized_names()
    {
        var categories = BuiltInCategories.Create();

        foreach (var (id, english, french, icon) in ExpectedNewBuiltIns)
        {
            var category = categories.Single(candidate => candidate.Id == id);
            Assert.True(category.IsBuiltIn, id);
            Assert.Equal(english, category.GetDisplayName("en"));
            Assert.Equal(french, category.GetDisplayName("fr"));
            Assert.Equal(icon, category.Icon);
        }
    }

    [Fact]
    public void New_built_ins_are_appended_after_the_original_twenty()
    {
        var categories = BuiltInCategories.Create();

        var expectedOrder = ExpectedNewBuiltIns.Select(item => item.Id).ToArray();
        Assert.Equal(expectedOrder, categories.Skip(20).Select(category => category.Id).ToArray());
        Assert.Equal(Enumerable.Range(20, 15), categories.Skip(20).Select(category => category.SortOrder));
        Assert.Equal(Enumerable.Range(0, 35), categories.Select(category => category.SortOrder));
    }

    [Fact]
    public void Every_built_in_has_a_known_icon_and_a_distinct_palette_color()
    {
        var categories = BuiltInCategories.Create();

        Assert.All(categories, category => Assert.True(CategoryIcons.IsKnown(category.Icon), category.Id));
        Assert.All(categories, category => Assert.NotNull(category.Color));
        Assert.Equal(
            categories.Count,
            categories.Select(category => category.Color).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_built_in_color_comes_from_the_shared_palette()
    {
        var palette = CategoryColors.Palette.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var category in BuiltInCategories.Create())
        {
            Assert.Contains(category.Color!, palette);
        }
    }

    [Fact]
    public void Identifiers_are_unique_and_never_empty()
    {
        var categories = BuiltInCategories.Create();
        var ids = categories.Select(category => category.Id).ToArray();

        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Sort_orders_are_contiguous_and_start_at_zero()
    {
        var sortOrders = BuiltInCategories.Create()
            .Select(category => category.SortOrder)
            .OrderBy(order => order)
            .ToArray();

        Assert.Equal(Enumerable.Range(0, sortOrders.Length), sortOrders);
    }

    [Fact]
    public void Every_category_is_translated_to_every_shipped_language()
    {
        // Derive the list from the embedded catalogs so adding a catalog without its 35
        // built-in category names fails here instead of shipping an English fallback.
        var languages = LanguageCatalogProvider
            .LoadAll(typeof(BuiltInCategories).Assembly)
            .Select(catalog => catalog.Info.Code)
            .ToArray();

        foreach (var category in BuiltInCategories.Create())
        {
            foreach (var language in languages)
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(category.GetDisplayName(language)),
                    $"{category.Id} has no {language} name.");
            }
        }
    }

    [Theory]
    [InlineData("gaming", "Giochi", "Spiele", "Videojuegos", "Jogos", "Игры", "Ігри")]
    [InlineData("history", "Storia", "Geschichte", "Historia", "História", "История", "Історія")]
    [InlineData("artificial-intelligence", "Intelligenza artificiale", "Künstliche Intelligenz", "Inteligencia artificial", "Inteligência artificial", "Искусственный интеллект", "Штучний інтелект")]
    [InlineData("diy", "Fai da te", "Heimwerken", "Bricolaje", "Faça você mesmo", "Своими руками", "Зроби сам")]
    public void New_language_names_are_actually_localized(
        string id,
        string italian,
        string german,
        string spanish,
        string portuguese,
        string russian,
        string ukrainian)
    {
        var category = BuiltInCategories.Create().Single(candidate => candidate.Id == id);

        Assert.Equal(italian, category.GetDisplayName("it"));
        Assert.Equal(german, category.GetDisplayName("de"));
        Assert.Equal(spanish, category.GetDisplayName("es"));
        Assert.Equal(portuguese, category.GetDisplayName("pt-BR"));
        Assert.Equal(russian, category.GetDisplayName("ru"));
        Assert.Equal(ukrainian, category.GetDisplayName("uk"));
    }

    [Fact]
    public void Arabic_names_are_actually_localized_for_known_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal("التاريخ", categories.Single(c => c.Id == BuiltInCategories.HistoryId).GetDisplayName("ar"));
        Assert.Equal("الأخبار", categories.Single(c => c.Id == BuiltInCategories.NewsId).GetDisplayName("ar"));
        Assert.Equal("الذكاء الاصطناعي",
            categories.Single(c => c.Id == BuiltInCategories.ArtificialIntelligenceId).GetDisplayName("ar"));
    }

    [Fact]
    public void French_names_are_actually_localized_for_known_categories()
    {
        var categories = BuiltInCategories.Create();

        Assert.Equal("Histoire", categories.Single(c => c.Id == BuiltInCategories.HistoryId).GetDisplayName("fr"));
        Assert.Equal("Actualités", categories.Single(c => c.Id == BuiltInCategories.NewsId).GetDisplayName("fr"));
        Assert.Equal("Intelligence artificielle",
            categories.Single(c => c.Id == BuiltInCategories.ArtificialIntelligenceId).GetDisplayName("fr"));
    }
}
