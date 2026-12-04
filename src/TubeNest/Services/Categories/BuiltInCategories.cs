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
            Build(GamingId, "Gaming", "Gaming", "الألعاب", 0, "gamepad", CategoryColors.Palette[0]),
            Build(ArtificialIntelligenceId, "Artificial Intelligence", "Intelligence artificielle", "الذكاء الاصطناعي", 1, "sparkle", CategoryColors.Palette[10]),
            Build(ScienceId, "Science", "Science", "العلوم", 2, "flask", CategoryColors.Palette[2]),
            Build(TechnologyId, "Technology", "Technologie", "التقنية", 3, "chip", CategoryColors.Palette[17]),
            Build(PoliticsId, "Politics", "Politique", "السياسة", 4, "politics", CategoryColors.Palette[11]),
            Build(HistoryId, "History", "Histoire", "التاريخ", 5, "history", CategoryColors.Palette[16]),
            Build(HumorId, "Humor", "Humour", "الفكاهة", 6, "smile", CategoryColors.Palette[5]),
            Build(DocumentariesId, "Documentaries", "Documentaires", "الأفلام الوثائقية", 7, "film", CategoryColors.Palette[9]),
            Build(NewsId, "News", "Actualités", "الأخبار", 8, "news", CategoryColors.Palette[15]),
            Build(MusicId, "Music", "Musique", "الموسيقى", 9, "music", CategoryColors.Palette[8]),
            Build(EducationId, "Education", "Éducation", "التعليم", 10, "book", CategoryColors.Palette[1]),
            Build(MiscellaneousId, "Miscellaneous", "Divers", "متنوع", 11, "compass", CategoryColors.Palette[18]),
            Build(ShowsId, "Shows", "Spectacles", "العروض", 12, "play", CategoryColors.Palette[19]),
            Build(MangaAnimeId, "Manga / Anime", "Manga / Anime", "مانغا / أنمي", 13, "brush", CategoryColors.Palette[7]),
            Build(ReligionId, "Religion", "Religion", "الدين", 14, "religion", CategoryColors.Palette[4]),
            Build(DiyId, "DIY", "DIY / Bricolage", "الأعمال اليدوية", 15, "tag", CategoryColors.Palette[13]),
            Build(NatureId, "Nature", "Nature", "الطبيعة", 16, "leaf", CategoryColors.Palette[3]),
            Build(AnimalsId, "Animals", "Animaux", "الحيوانات", 17, "paw", CategoryColors.Palette[12]),
            Build(CookingId, "Cooking", "Cuisine", "الطبخ", 18, "pot", CategoryColors.Palette[6]),
            Build(TutorialsId, "Tutorials", "Tutoriels", "الدروس", 19, "graduation", CategoryColors.Palette[14]),

            // Appended in release order after the original 20. Never reorder or reuse an ID.
            Build(TravelId, "Travel", "Voyages", "السفر", 20, "plane", CategoryColors.Palette[20]),
            Build(MoviesSeriesId, "Movies & Series", "Films et séries", "الأفلام والمسلسلات", 21, "clapper", CategoryColors.Palette[21]),
            Build(DesignId, "Design", "Design", "التصميم", 22, "pen", CategoryColors.Palette[22]),
            Build(MythologyId, "Mythology", "Mythologie", "الأساطير", 23, "temple", CategoryColors.Palette[23]),
            Build(ThrillerCrimeId, "Thriller & Crime", "Thriller et crime", "الإثارة والجريمة", 24, "magnifier", CategoryColors.Palette[24]),
            Build(BooksStoriesId, "Books & Stories", "Livres et histoires", "الكتب والقصص", 25, "bookmark", CategoryColors.Palette[25]),
            Build(AsmrId, "ASMR", "ASMR", "ASMR", 26, "wave", CategoryColors.Palette[26]),
            Build(VlogsId, "Vlogs", "Vlogs", "فلوقات", 27, "camera", CategoryColors.Palette[27]),
            Build(AnimatedBackgroundsId, "Animated Backgrounds", "Fonds animés", "خلفيات متحركة", 28, "image", CategoryColors.Palette[28]),
            Build(PodcastsId, "Podcasts", "Podcasts", "البودكاست", 29, "microphone", CategoryColors.Palette[29]),
            Build(ArtsId, "Arts", "Arts", "الفنون", 30, "palette", CategoryColors.Palette[30]),
            Build(MagicTricksId, "Magic & Tricks", "Magie et tours", "السحر والحيل", 31, "wand", CategoryColors.Palette[31]),
            Build(AudiobooksId, "Audiobooks", "Livres audio", "الكتب الصوتية", 32, "headphones", CategoryColors.Palette[32]),
            Build(PcConsolesId, "PC & Consoles", "PC et consoles", "الحاسوب وأجهزة الألعاب", 33, "monitor", CategoryColors.Palette[33]),
            Build(RestorationRepairId, "Restoration & Repair", "Restauration et réparation", "الترميم والإصلاح", 34, "wrench", CategoryColors.Palette[34]),
        };
    }

    private static Category Build(
        string id,
        string englishName,
        string frenchName,
        string arabicName,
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
            ["ar"] = arabicName,
        },
        Icon = icon,
        Color = color,
        SortOrder = sortOrder,
        IsBuiltIn = true,
    };
}
