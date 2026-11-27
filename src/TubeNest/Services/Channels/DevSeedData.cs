#if DEBUG
using TubeNest.Models;
using TubeNest.Services.Categories;

namespace TubeNest.Services.Channels;

/// <summary>
/// DEVELOPMENT ONLY. Fictional sample channels used to exercise the grid and list views
/// before channel persistence (Phase 3) and channel creation (Phase 5) exist.
/// This type is compiled only in Debug builds; release builds never see it.
/// </summary>
public static class DevSeedData
{
    private static readonly DateTimeOffset BaseDate = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a fresh set of sample channels. Nothing here touches the network.</summary>
    public static IReadOnlyList<Channel> CreateChannels() => new List<Channel>
    {
        Seed("Deep Field Studios", BuiltInCategories.ScienceId, "@deepfieldstudios", true, 0, 2,
            "Long-form explainers about astronomy and the instruments that study the sky."),
        Seed("Orbital Notes", BuiltInCategories.ScienceId, "@orbitalnotes", false, 1, 9,
            "Short updates on missions, launches and orbital mechanics."),
        Seed("Pixel Forge", BuiltInCategories.GamingId, "@pixelforge", false, 0, 4,
            "Design breakdowns and retrospectives on classic game systems."),
        Seed("Signal & Noise", BuiltInCategories.TechnologyId, "@signalnoise", true, 0, 6,
            "Practical deep dives into networking, audio gear and small electronics."),
        Seed("The Quiet Workshop", BuiltInCategories.DiyId, "@quietworkshop", false, 0, 12,
            "Hand-tool woodworking projects filmed without narration."),
        Seed("Atlas of Empires", BuiltInCategories.HistoryId, "@atlasofempires", false, 0, 21,
            "Maps, trade routes and the slow rise and fall of states."),
        Seed("Night Shift Comedy", BuiltInCategories.HumorId, "@nightshiftcomedy", false, 0, 15,
            "Sketch comedy recorded after midnight in a very small studio."),
        Seed("L'Atelier des Images", BuiltInCategories.DocumentariesId, "@atelierimages", false, 0, 33,
            "Documentaries about photographers, printers and film laboratories."),
        Seed("Marginalia", BuiltInCategories.EducationId, "@marginalia", false, 0, 18,
            "Study techniques, note-taking systems and reading habits."),
        Seed("Kitchen Physics", BuiltInCategories.EducationId, "@kitchenphysics", false, 1, 27,
            "Why bread rises, why caramel burns, and other edible experiments."),
        Seed("Field Recordings", BuiltInCategories.MusicId, "@fieldrecordings", false, 0, 41,
            "Ambient recordings from coastlines, forests and city courtyards."),
        Seed("The Long Read", BuiltInCategories.NewsId, "@thelongread", false, 0, 11,
            "Weekly context on stories that outlive the news cycle."),
        Seed("Wild Frame", BuiltInCategories.NatureId, "@wildframe", true, 0, 5,
            "Wildlife cinematography from temperate forests and wetlands."),
        Seed("Paper Lantern", BuiltInCategories.MangaAnimeId, "@paperlantern", false, 0, 24,
            "Ink, panel layout and the craft behind sequential art."),
        Seed("Slow Roads", BuiltInCategories.MiscellaneousId, "@slowroads", false, 0, 38,
            "Quiet travel films about small towns and long train journeys."),
        Seed("Kitchen Table Talks", null, "@kitchentabletalks", false, 0, 30,
            "Unedited conversations that have not been filed under a topic yet."),
    };

    private static Channel Seed(
        string name,
        string? categoryId,
        string handle,
        bool favorite,
        int sortOrder,
        int daysAgo,
        string description) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Handle = handle,
        Url = $"https://www.youtube.com/{handle}",
        Description = description,
        CategoryId = categoryId,
        IsFavorite = favorite,
        SortOrder = sortOrder,
        DateAdded = BaseDate.AddDays(-daysAgo),
        IsSample = true,
    };
}
#endif
