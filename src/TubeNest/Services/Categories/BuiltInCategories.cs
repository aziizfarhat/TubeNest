using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// The 18 built-in categories. Their IDs are stable and must never change, because
/// channels reference categories by ID only. Custom categories arrive in Phase 4.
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

    /// <summary>Creates a fresh, ordered copy of the built-in categories.</summary>
    public static IReadOnlyList<Category> Create()
    {
        return new List<Category>
        {
            Build(GamingId, "Gaming", "Gaming", 0, "gamepad"),
            Build(ArtificialIntelligenceId, "Artificial Intelligence", "Intelligence artificielle", 1, "sparkle"),
            Build(ScienceId, "Science", "Science", 2, "flask"),
            Build(TechnologyId, "Technology", "Technologie", 3, "chip"),
            Build(PoliticsId, "Politics", "Politique", 4, "politics"),
            Build(HistoryId, "History", "Histoire", 5, "history"),
            Build(HumorId, "Humor", "Humour", 6, "smile"),
            Build(DocumentariesId, "Documentaries", "Documentaires", 7, "film"),
            Build(NewsId, "News", "Actualités", 8, "news"),
            Build(MusicId, "Music", "Musique", 9, "music"),
            Build(EducationId, "Education", "Éducation", 10, "book"),
            Build(MiscellaneousId, "Miscellaneous", "Divers", 11, "compass"),
            Build(ShowsId, "Shows", "Spectacles", 12, "play"),
            Build(MangaAnimeId, "Manga / Anime", "Manga / Anime", 13, "brush"),
            Build(ReligionId, "Religion", "Religion", 14, "religion"),
            Build(DiyId, "DIY", "DIY / Bricolage", 15, "tag"),
            Build(NatureId, "Nature", "Nature", 16, "leaf"),
            Build(AnimalsId, "Animals", "Animaux", 17, "paw"),
        };
    }

    private static Category Build(
        string id,
        string englishName,
        string frenchName,
        int sortOrder,
        string icon) => new()
    {
        Id = id,
        BaseName = englishName,
        Translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = englishName,
            ["fr"] = frenchName,
        },
        Icon = icon,
        SortOrder = sortOrder,
        IsBuiltIn = true,
    };
}
