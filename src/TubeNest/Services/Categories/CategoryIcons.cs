namespace TubeNest.Services.Categories;

/// <summary>One icon of the small embedded vector set used by categories.</summary>
/// <param name="Key">Stable key stored in <c>categories.json</c>.</param>
/// <param name="PathData">SVG path data drawn in a 24 × 24 box.</param>
public sealed record CategoryIconDefinition(string Key, string PathData);

/// <summary>
/// The embedded icon set. Plain path strings keep the set small and free of image files or
/// platform-specific dependencies; the Avalonia layer parses them into geometries.
/// </summary>
public static class CategoryIcons
{
    public const string DefaultKey = "tag";

    private static readonly CategoryIconDefinition[] Definitions =
    {
        new("tag", "M3,3 H11 L21,13 L13,21 L3,11 Z M7,6 A2,2 0 1 0 7,10 A2,2 0 1 0 7,6 Z"),
        new("gamepad", "M7,6 H17 C19.8,6 22,8.2 22,11 V14 C22,16.2 20.2,18 18,18 C16.9,18 15.8,17.6 15,16.8 L13.8,15.5 H10.2 L9,16.8 C8.2,17.6 7.1,18 6,18 C3.8,18 2,16.2 2,14 V11 C2,8.2 4.2,6 7,6 Z M8,9.5 H9.5 V11 H11 V12.5 H9.5 V14 H8 V12.5 H6.5 V11 H8 Z M16,10 A1.2,1.2 0 1 1 16,12.4 A1.2,1.2 0 1 1 16,10 Z M18.2,12.4 A1.2,1.2 0 1 1 18.2,14.8 A1.2,1.2 0 1 1 18.2,12.4 Z"),
        new("sparkle", "M12,2 L14,9 L21,11 L14,13 L12,20 L10,13 L3,11 L10,9 Z M19,2 L19.8,4.2 L22,5 L19.8,5.8 L19,8 L18.2,5.8 L16,5 L18.2,4.2 Z"),
        new("flask", "M9,2 H15 V4 H14 V9 L20.2,19.4 C20.8,20.5 20,22 18.7,22 H5.3 C4,22 3.2,20.5 3.8,19.4 L10,9 V4 H9 Z M7,16 H17 L19,19.5 H5 Z"),
        new("chip", "M7,7 H17 V17 H7 Z M9,9 V15 H15 V9 Z M4,9 H2 V11 H4 Z M4,13 H2 V15 H4 Z M20,9 H22 V11 H20 Z M20,13 H22 V15 H20 Z M9,4 H11 V2 H9 Z M13,4 H15 V2 H13 Z M9,22 H11 V20 H9 Z M13,22 H15 V20 H13 Z"),
        new("politics", "M12,2 L22,8 H2 Z M4,10 H7 V19 H4 Z M10,10 H13 V19 H10 Z M16,10 H19 V19 H16 Z M2,21 H22 V23 H2 Z"),
        new("history", "M12,3 A9,9 0 1 1 4.5,7.5 L2,5 V11 H8 L5.6,8.6 A7,7 0 1 0 12,5 Z M11,7 H13 V12.5 L17,15 L16,16.7 L11,14 Z"),
        new("smile", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M8.5,9 A1.5,1.5 0 1 0 8.5,6 A1.5,1.5 0 1 0 8.5,9 Z M15.5,9 A1.5,1.5 0 1 0 15.5,6 A1.5,1.5 0 1 0 15.5,9 Z M6.5,13 H17.5 C17,16.4 14.8,18.5 12,18.5 C9.2,18.5 7,16.4 6.5,13 Z"),
        new("film", "M2,6 H15 V18 H2 Z M17,10 L22,7 V17 L17,14 Z M4,8 H13 V16 H4 Z"),
        new("news", "M3,3 H21 V21 H3 Z M5,5 V19 H19 V5 Z M7,7 H13 V13 H7 Z M15,7 H17 V9 H15 Z M15,11 H17 V13 H15 Z M7,15 H17 V17 H7 Z"),
        new("music", "M9,3 L21,1 V6 L9,8 Z M9,8 C7.3,8 6,9.3 6,11 C6,12.7 7.3,14 9,14 C10.7,14 12,12.7 12,11 Z M21,1 V13 C21,14.7 19.7,16 18,16 C16.3,16 15,14.7 15,13 C15,11.3 16.3,10 18,10 C18.7,10 19.4,10.2 20,10.6 V3 Z"),
        new("book", "M4,3 H10 C11.1,3 12,3.9 12,5 V20 C11.2,19.3 10.2,19 9,19 H4 Z M20,3 H14 C12.9,3 12,3.9 12,5 V20 C12.8,19.3 13.8,19 15,19 H20 Z"),
        new("compass", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M16,8 L13.5,13.5 L8,16 L10.5,10.5 Z"),
        new("play", "M8,5 L19,12 L8,19 Z"),
        new("brush", "M12,2 C6.5,2 2,6.5 2,12 C2,17.5 6.5,22 12,22 C13.7,22 15,20.7 15,19 C15,18.2 14.7,17.5 14.2,16.9 C13.7,16.3 13.4,15.6 13.4,14.8 C13.4,13.7 14.3,12.8 15.4,12.8 H18 C20.2,12.8 22,11 22,8.8 C22,5 17.5,2 12,2 Z"),
        new("religion", "M11,2 H13 V9 H20 V11 H13 V22 H11 V11 H4 V9 H11 Z"),
        new("leaf", "M20,3 C11,3 4,8 4,15 C4,17.5 5,19.5 6.5,21 L8,19.5 C7,18.3 6.5,16.8 6.5,15 C6.5,10 12,6.5 18,6.2 C17,10 14.5,13 11,14.5 L12.5,16 C17,14 20,9.6 20,4 Z"),
        new("paw", "M6,10 A2,2 0 1 0 6,6 A2,2 0 1 0 6,10 Z M10,7 A2,2 0 1 0 10,3 A2,2 0 1 0 10,7 Z M15,7 A2,2 0 1 0 15,3 A2,2 0 1 0 15,7 Z M19,10 A2,2 0 1 0 19,6 A2,2 0 1 0 19,10 Z M12.5,10 C9.5,10 6,13 6,16.5 C6,18.5 7.5,20 9.5,20 C10.6,20 11.5,19.5 12.5,19.5 C13.5,19.5 14.4,20 15.5,20 C17.5,20 19,18.5 19,16.5 C19,13 15.5,10 12.5,10 Z"),
        new("globe", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M11,4.2 V19.8 C7.5,19.3 4.7,16.3 4.2,12 C4.7,7.7 7.5,4.7 11,4.2 Z M13,4.2 C16.5,4.7 19.3,7.7 19.8,12 C19.3,16.3 16.5,19.3 13,19.8 Z"),
        new("star", "M12,2 L15,9 L22,10 L17,15 L18.5,22 L12,18.5 L5.5,22 L7,15 L2,10 L9,9 Z"),
        new("heart", "M12,21 C12,21 2,14.5 2,8.5 C2,5.5 4.5,3 7.5,3 C9.5,3 11.2,4.2 12,5.8 C12.8,4.2 14.5,3 16.5,3 C19.5,3 22,5.5 22,8.5 C22,14.5 12,21 12,21 Z"),
        new("folder", "M2,4 H9 L11,7 H22 V20 H2 Z"),
        new("pot", "M4,10 H20 V15 C20,18.3 17.3,21 14,21 H10 C6.7,21 4,18.3 4,15 Z M2.5,10 H4 V13 H2.5 Z M20,10 H21.5 V13 H20 Z M6,8 H18 V10 H6 Z M11,5 H13 V8 H11 Z"),
        new("graduation", "M12,2 L23,8 L12,14 L1,8 Z M5,10.5 L12,14 L19,10.5 V15.5 C19,17.9 15.9,20 12,20 C8.1,20 5,17.9 5,15.5 Z M21,8.5 H22 V14 H21 Z M21.5,14 A1.5,1.5 0 1 0 21.5,17 A1.5,1.5 0 1 0 21.5,14 Z"),
    };

    private static readonly Dictionary<string, CategoryIconDefinition> ByKey =
        Definitions.ToDictionary(definition => definition.Key, StringComparer.Ordinal);

    /// <summary>Every icon of the embedded set, in display order.</summary>
    public static IReadOnlyList<CategoryIconDefinition> All { get; } = Definitions;

    /// <summary>True when <paramref name="key"/> names an icon of the embedded set.</summary>
    public static bool IsKnown(string? key) =>
        !string.IsNullOrWhiteSpace(key) && ByKey.ContainsKey(key);

    /// <summary>The icon definition, or <c>null</c> for an unknown key.</summary>
    public static CategoryIconDefinition? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : ByKey.GetValueOrDefault(key);

    /// <summary>Default icon for a built-in category, based on its stable ID.</summary>
    public static string DefaultFor(string builtInId) => builtInId switch
    {
        BuiltInCategories.GamingId => "gamepad",
        BuiltInCategories.ArtificialIntelligenceId => "sparkle",
        BuiltInCategories.ScienceId => "flask",
        BuiltInCategories.TechnologyId => "chip",
        BuiltInCategories.PoliticsId => "politics",
        BuiltInCategories.HistoryId => "history",
        BuiltInCategories.HumorId => "smile",
        BuiltInCategories.DocumentariesId => "film",
        BuiltInCategories.NewsId => "news",
        BuiltInCategories.MusicId => "music",
        BuiltInCategories.EducationId => "book",
        BuiltInCategories.MiscellaneousId => "compass",
        BuiltInCategories.ShowsId => "play",
        BuiltInCategories.MangaAnimeId => "brush",
        BuiltInCategories.ReligionId => "religion",
        BuiltInCategories.DiyId => "tag",
        BuiltInCategories.NatureId => "leaf",
        BuiltInCategories.AnimalsId => "paw",
        BuiltInCategories.CookingId => "pot",
        BuiltInCategories.TutorialsId => "graduation",
        _ => DefaultKey,
    };
}
