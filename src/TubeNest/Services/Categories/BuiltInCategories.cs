using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// The 35 built-in categories. Their IDs are stable and must never change, because
/// channels reference categories by ID only. Custom categories are merged on top.
/// The last 15 were appended in a later release; existing IDs and order never move.
/// </summary>
public static class BuiltInCategories
{
    public const string GamingId = "gaming";
    public const string ArtificialIntelligenceId = "artificial-intelligence";
    public const string ScienceId = "science";
    public const string TechnologyId = "technology";
    public const string PoliticsId = "politics";
    public const string HistoryId = "history";
    public const string HumorId = "humor";
    public const string DocumentariesId = "documentaries";
    public const string NewsId = "news";
    public const string MusicId = "music";
    public const string EducationId = "education";
    public const string MiscellaneousId = "miscellaneous";
    public const string ShowsId = "shows";
    public const string MangaAnimeId = "manga-anime";
    public const string ReligionId = "religion";
    public const string DiyId = "diy";
    public const string NatureId = "nature";
    public const string AnimalsId = "animals";
    public const string CookingId = "cooking";
    public const string TutorialsId = "tutorials";

    public const string TravelId = "travel";
    public const string MoviesSeriesId = "movies-series";
    public const string DesignId = "design";
    public const string MythologyId = "mythology";
    public const string ThrillerCrimeId = "thriller-crime";
    public const string BooksStoriesId = "books-stories";
    public const string AsmrId = "asmr";
    public const string VlogsId = "vlogs";
    public const string AnimatedBackgroundsId = "animated-backgrounds";
    public const string PodcastsId = "podcasts";
    public const string ArtsId = "arts";
    public const string MagicTricksId = "magic-tricks";
    public const string AudiobooksId = "audiobooks";
    public const string PcConsolesId = "pc-consoles";
    public const string RestorationRepairId = "restoration-repair";

    /// <summary>Creates a fresh, ordered copy of the built-in categories.</summary>
    public static IReadOnlyList<Category> Create()
    {
        // Each built-in gets its own color from the shared palette, so every sidebar entry shows
        // the same kind of dot as a custom category. IDs, not colors, are the stable contract.
        return new List<Category>
        {
            Build(GamingId, "Gaming", "Gaming", 0, "gamepad", CategoryColors.Palette[0]),
            Build(ArtificialIntelligenceId, "Artificial Intelligence", "Intelligence artificielle", 1, "sparkle", CategoryColors.Palette[10]),
            Build(ScienceId, "Science", "Science", 2, "flask", CategoryColors.Palette[2]),
            Build(TechnologyId, "Technology", "Technologie", 3, "chip", CategoryColors.Palette[17]),
            Build(PoliticsId, "Politics", "Politique", 4, "politics", CategoryColors.Palette[11]),
            Build(HistoryId, "History", "Histoire", 5, "history", CategoryColors.Palette[16]),
            Build(HumorId, "Humor", "Humour", 6, "smile", CategoryColors.Palette[5]),
            Build(DocumentariesId, "Documentaries", "Documentaires", 7, "film", CategoryColors.Palette[9]),
            Build(NewsId, "News", "Actualités", 8, "news", CategoryColors.Palette[15]),
            Build(MusicId, "Music", "Musique", 9, "music", CategoryColors.Palette[8]),
            Build(EducationId, "Education", "Éducation", 10, "book", CategoryColors.Palette[1]),
            Build(MiscellaneousId, "Miscellaneous", "Divers", 11, "compass", CategoryColors.Palette[18]),
            Build(ShowsId, "Shows", "Spectacles", 12, "play", CategoryColors.Palette[19]),
            Build(MangaAnimeId, "Manga / Anime", "Manga / Anime", 13, "brush", CategoryColors.Palette[7]),
            Build(ReligionId, "Religion", "Religion", 14, "religion", CategoryColors.Palette[4]),
            Build(DiyId, "DIY", "DIY / Bricolage", 15, "tag", CategoryColors.Palette[13]),
            Build(NatureId, "Nature", "Nature", 16, "leaf", CategoryColors.Palette[3]),
            Build(AnimalsId, "Animals", "Animaux", 17, "paw", CategoryColors.Palette[12]),
            Build(CookingId, "Cooking", "Cuisine", 18, "pot", CategoryColors.Palette[6]),
            Build(TutorialsId, "Tutorials", "Tutoriels", 19, "graduation", CategoryColors.Palette[14]),

            // Appended in release order after the original 20. Never reorder or reuse an ID.
            Build(TravelId, "Travel", "Voyages", 20, "plane", CategoryColors.Palette[20]),
            Build(MoviesSeriesId, "Movies & Series", "Films et séries", 21, "clapper", CategoryColors.Palette[21]),
            Build(DesignId, "Design", "Design", 22, "pen", CategoryColors.Palette[22]),
            Build(MythologyId, "Mythology", "Mythologie", 23, "temple", CategoryColors.Palette[23]),
            Build(ThrillerCrimeId, "Thriller & Crime", "Thriller et crime", 24, "magnifier", CategoryColors.Palette[24]),
            Build(BooksStoriesId, "Books & Stories", "Livres et histoires", 25, "bookmark", CategoryColors.Palette[25]),
            Build(AsmrId, "ASMR", "ASMR", 26, "wave", CategoryColors.Palette[26]),
            Build(VlogsId, "Vlogs", "Vlogs", 27, "camera", CategoryColors.Palette[27]),
            Build(AnimatedBackgroundsId, "Animated Backgrounds", "Fonds animés", 28, "image", CategoryColors.Palette[28]),
            Build(PodcastsId, "Podcasts", "Podcasts", 29, "microphone", CategoryColors.Palette[29]),
            Build(ArtsId, "Arts", "Arts", 30, "palette", CategoryColors.Palette[30]),
            Build(MagicTricksId, "Magic & Tricks", "Magie et tours", 31, "wand", CategoryColors.Palette[31]),
            Build(AudiobooksId, "Audiobooks", "Livres audio", 32, "headphones", CategoryColors.Palette[32]),
            Build(PcConsolesId, "PC & Consoles", "PC et consoles", 33, "monitor", CategoryColors.Palette[33]),
            Build(RestorationRepairId, "Restoration & Repair", "Restauration et réparation", 34, "wrench", CategoryColors.Palette[34]),
        };
    }

    private static Category Build(
        string id,
        string englishName,
        string frenchName,
        int sortOrder,
        string icon,
        string color) => new()
    {
        Id = id,
        BaseName = englishName,
        Translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = englishName,
            ["fr"] = frenchName,
        },
        Icon = icon,
        Color = color,
        SortOrder = sortOrder,
        IsBuiltIn = true,
    };
}
