namespace TubeNest.Services.Categories;

/// <summary>One icon of the small embedded vector set used by categories.</summary>
/// <param name="Key">Stable key stored in <c>categories.json</c>.</param>
/// <param name="PathData">SVG path data drawn in a 24 × 24 box.</param>
/// <param name="MirrorInRtl">
/// True only for glyphs that carry reading-direction meaning. Category icons illustrate a
/// topic, not a direction, so every entry keeps the default false.
/// </param>
public sealed record CategoryIconDefinition(string Key, string PathData, bool MirrorInRtl = false);

/// <summary>
/// The embedded icon set. Plain path strings keep the set small and free of image files or
/// platform-specific dependencies; the Avalonia layer parses them into geometries.
/// </summary>
public static class CategoryIcons
{
    public const string DefaultKey = "tag";

    /// <summary>Icon of the virtual Uncategorized entry: a folder, not a catalog icon.</summary>
    public const string UncategorizedKey = "folder";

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

        // Added with the 15 appended built-ins. Keys are stable and stored in categories.json.
        new("plane", "M2,11 L22,3 L14,21 L10.5,13.5 Z M10.5,13.5 L22,3 L10,12 Z"),
        new("clapper", "M2,9 H22 V20 H2 Z M2,9 L4,4 H22 L20,9 Z"),
        new("pen", "M3,17 L14,6 L18,10 L7,21 H3 Z M14,6 L16,4 C17.2,2.8 19,2.8 20.2,4 C21.4,5.2 21.4,7 20.2,8.2 L18,10 Z"),
        new("temple", "M12,2 L22,8 H2 Z M5,9 H8 V18 H5 Z M10.5,9 H13.5 V18 H10.5 Z M16,9 H19 V18 H16 Z M2,20 H22 V22 H2 Z"),
        new("magnifier", "M10,2 A8,8 0 1 0 10,18 A8,8 0 1 0 10,2 Z M10,5 A5,5 0 1 1 10,15 A5,5 0 1 1 10,5 Z M15.5,15.5 L21,21 L19.5,22.5 L14,17 Z"),
        new("bookmark", "M5,2 H19 V22 L12,17 L5,22 Z"),
        new("wave", "M3,9 H5 V15 H3 Z M7,6 H9 V18 H7 Z M11,3 H13 V21 H11 Z M15,7 H17 V17 H15 Z M19,10 H21 V14 H19 Z"),
        new("camera", "M2,7 H15 V17 H2 Z M17,10 L22,7 V17 L17,14 Z M5,10 H12 V14 H5 Z"),
        new("image", "M2,4 H22 V20 H2 Z M6,16 L9,12 L12,15 L14,13 L18,17 H6 Z M16,9 A1.5,1.5 0 1 0 16,6 A1.5,1.5 0 1 0 16,9 Z"),
        new("microphone", "M12,2 A3,3 0 0 1 15,5 V12 A3,3 0 0 1 9,12 V5 A3,3 0 0 1 12,2 Z M5,11 H7 V12 A5,5 0 0 0 17,12 V11 H19 V12 A7,7 0 0 1 13,18.9 V22 H11 V18.9 A7,7 0 0 1 5,12 Z"),
        new("palette", "M12,2 C6.5,2 2,6.5 2,12 C2,17.5 6.5,22 12,22 C13.7,22 15,20.7 15,19 C15,18.2 14.7,17.5 14.2,16.9 C13.7,16.3 13.4,15.6 13.4,14.8 C13.4,13.7 14.3,12.8 15.4,12.8 H18 C20.2,12.8 22,11 22,8.8 C22,5 17.5,2 12,2 Z M6,12 A1.5,1.5 0 1 0 6,9 A1.5,1.5 0 1 0 6,12 Z M9,8 A1.5,1.5 0 1 0 9,5 A1.5,1.5 0 1 0 9,8 Z M14,7 A1.5,1.5 0 1 0 14,4 A1.5,1.5 0 1 0 14,7 Z"),
        new("wand", "M4,20 L16,8 L18,10 L6,22 Z M15,3 L15.8,5.2 L18,6 L15.8,6.8 L15,9 L14.2,6.8 L12,6 L14.2,5.2 Z M20,10 L20.6,11.7 L22.3,12.3 L20.6,12.9 L20,14.6 L19.4,12.9 L17.7,12.3 L19.4,11.7 Z"),
        new("headphones", "M12,3 A9,9 0 0 0 3,12 V19 C3,20.7 4.3,22 6,22 H8 V14 H5 V12 A7,7 0 0 1 19,12 V14 H16 V22 H18 C19.7,22 21,20.7 21,19 V12 A9,9 0 0 0 12,3 Z"),
        new("monitor", "M2,4 H22 V16 H2 Z M4,6 V14 H20 V6 Z M8,18 H16 V20 H8 Z M11,16 H13 V18 H11 Z"),
        new("wrench", "M14.5,2 C11.5,2 9,4.5 9,7.5 C9,8.3 9.2,9 9.5,9.7 L2,17.2 L4.8,20 L12.3,12.5 C13,12.8 13.7,13 14.5,13 C17.5,13 20,10.5 20,7.5 C20,6.7 19.8,6 19.5,5.3 L16.5,8.3 L14.7,6.5 L17.7,3.5 C17,3.2 16.3,3 15.5,3 Z"),

        // Wider choice added for custom categories. Keys are stable and stored in categories.json.
        new("rocket", "M12,2 C15,5 16,9 16,13 L19,16 V19 L14,17.2 C13.4,18.7 12.8,20.2 12,22 C11.2,20.2 10.6,18.7 10,17.2 L5,19 V16 L8,13 C8,9 9,5 12,2 Z M12,7 A2,2 0 1 0 12,11 A2,2 0 1 0 12,7 Z"),
        new("bell", "M12,2 A2,2 0 0 1 14,4 V4.6 C17,5.5 18,8 18,11 V16 L21,19 H3 L6,16 V11 C6,8 7,5.5 10,4.6 V4 A2,2 0 0 1 12,2 Z M9.5,20 H14.5 C14,21.4 13.1,22 12,22 C10.9,22 10,21.4 9.5,20 Z"),
        new("flag", "M5,2 V22 H7 V14 H19 L16,10.5 L19,7 H7 V2 Z"),
        new("gift", "M3,8 H21 V11 H3 Z M5,11 H19 V21 H5 Z M7,13 V19 H17 V13 Z M11,11 H13 V13 H11 Z M11,19 H13 V21 H11 Z M12,8 C10,8 7,7.5 7,5.5 C7,4 8,3 9.5,3 C11,3 12,5 12,8 Z M12,8 C14,8 17,7.5 17,5.5 C17,4 16,3 14.5,3 C13,3 12,5 12,8 Z"),
        new("clock", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,4 A8,8 0 1 1 12,20 A8,8 0 1 1 12,4 Z M11,7 H13 V12.3 L16.4,14.3 L15.4,16 L11,13.6 Z"),
        new("calendar", "M4,4 H20 V22 H4 Z M6,9 V20 H18 V9 Z M7,1 H9 V4 H7 Z M15,1 H17 V4 H15 Z M8,11 H10 V13 H8 Z M12,11 H14 V13 H12 Z M16,11 H18 V13 H16 Z M8,15 H10 V17 H8 Z M12,15 H14 V17 H12 Z"),
        new("chart", "M3,3 H5 V21 H21 V23 H3 Z M7,14 H10 V20 H7 Z M12,9 H15 V20 H12 Z M17,4 H20 V20 H17 Z"),
        new("pie", "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,12 L13,3.1 A9,9 0 0 1 20.9,11 Z"),
        new("cloud", "M6,19 C3.3,19 1,16.7 1,14 C1,11.4 2.9,9.3 5.5,8.9 C6.4,5.6 9.2,3.2 12.5,3.2 C15.9,3.2 18.7,5.6 19.4,8.9 C21.4,9.4 23,11.3 23,13.5 C23,16.5 20.6,19 17.5,19 Z"),
        new("sun", "M12,7 A5,5 0 1 0 12,17 A5,5 0 1 0 12,7 Z M11,1 H13 V4 H11 Z M11,20 H13 V23 H11 Z M1,11 H4 V13 H1 Z M20,11 H23 V13 H20 Z M4.2,2.8 L6.4,5 L4.9,6.5 L2.7,4.3 Z M19.1,17.5 L21.3,19.7 L19.8,21.2 L17.6,19 Z M2.8,19.8 L5,17.6 L6.5,19.1 L4.3,21.3 Z M17.5,4.9 L19.7,2.7 L21.2,4.2 L19,6.4 Z"),
        new("moon", "M20,15.5 C18.8,16.1 17.5,16.4 16.1,16.4 C11.4,16.4 7.6,12.6 7.6,7.9 C7.6,6.5 7.9,5.2 8.5,4 C4.9,5.3 2.3,8.7 2.3,12.7 C2.3,17.8 6.5,22 11.6,22 C15.6,22 19,19.4 20,15.5 Z"),
        new("fire", "M12,2 C14,6 18,8.5 18,13.5 C18,17.6 15.3,21 12,21 C8.7,21 6,17.6 6,13.5 C6,10.5 8,8 10,6 C10.5,8.5 11.5,9.5 12,9.5 C12.8,7 12.8,4.5 12,2 Z"),
        new("snowflake", "M11,1 H13 V23 H11 Z M3,6.5 L4.7,5.5 L21,16.5 L19.3,17.5 Z M3,17.5 L4.7,18.5 L21,7.5 L19.3,6.5 Z"),
        new("water", "M12,2 C12,2 5,10 5,15 A7,7 0 0 0 19,15 C19,10 12,2 12,2 Z"),
        new("shield", "M12,2 L21,5 V12 C21,17 17,20.5 12,22 C7,20.5 3,17 3,12 V5 Z M12,4.3 L5,6.7 V12 C5,15.9 8,18.8 12,20.1 C16,18.8 19,15.9 19,12 V6.7 Z"),
        new("key", "M15,2 A7,7 0 1 0 10.1,13.9 L2,22 V23 H5 V20 H7 V18 H9 V16 L13.1,11.9 A7,7 0 0 0 15,2 Z M16.5,5.5 A1.5,1.5 0 1 0 16.5,8.5 A1.5,1.5 0 1 0 16.5,5.5 Z"),
        new("lock", "M6,10 H18 V22 H6 Z M8,10 V7 A4,4 0 0 1 16,7 V10 H14 V7 A2,2 0 0 0 10,7 V10 Z M11,14 H13 V18 H11 Z"),
        new("cart", "M2,3 H6 L7.5,9 H22 L19,16 H8 L6.5,10 H2 Z M9,18 A2,2 0 1 0 9,22 A2,2 0 1 0 9,18 Z M17,18 A2,2 0 1 0 17,22 A2,2 0 1 0 17,18 Z"),
        new("coffee", "M3,8 H17 V15 C17,18.3 14.3,21 11,21 H9 C5.7,21 3,18.3 3,15 Z M18,9 H20 C21.7,9 23,10.3 23,12 C23,13.7 21.7,15 20,15 H18 Z M1,22 H19 V23 H1 Z"),
        new("pizza", "M12,2 L22,21 C19,22 15.5,22.7 12,22.7 C8.5,22.7 5,22 2,21 Z M9,11 A1.5,1.5 0 1 0 9,14 A1.5,1.5 0 1 0 9,11 Z M14,14 A1.5,1.5 0 1 0 14,17 A1.5,1.5 0 1 0 14,14 Z M11,18 A1.5,1.5 0 1 0 11,21 A1.5,1.5 0 1 0 11,18 Z"),
        new("dumbbell", "M2,9 H4 V15 H2 Z M5,7 H7 V17 H5 Z M7,11 H17 V13 H7 Z M17,7 H19 V17 H17 Z M20,9 H22 V15 H20 Z"),
        new("car", "M3,11 L5,6 H19 L21,11 V17 H3 Z M5,12.5 V15.5 H19 V12.5 Z M7,17 A1.5,1.5 0 1 0 7,20 A1.5,1.5 0 1 0 7,17 Z M17,17 A1.5,1.5 0 1 0 17,20 A1.5,1.5 0 1 0 17,17 Z"),
        new("home", "M12,2 L2,10 V22 H9 V15 H15 V22 H22 V10 Z"),
        new("pin", "M12,2 C8.1,2 5,5.1 5,9 C5,14.5 12,22 12,22 C12,22 19,14.5 19,9 C19,5.1 15.9,2 12,2 Z M12,6 A3,3 0 1 0 12,12 A3,3 0 1 0 12,6 Z"),
        new("bulb", "M12,2 C8.1,2 5,5.1 5,9 C5,11.8 6.6,14.2 9,15.4 V17 H15 V15.4 C17.4,14.2 19,11.8 19,9 C19,5.1 15.9,2 12,2 Z M10,18 H14 V19 H10 Z M10.5,20 H13.5 V21.5 H10.5 Z"),
        new("map", "M2,4 L8,2 L16,5 L22,2 V20 L16,23 L8,20 L2,23 Z M4,6.5 V20 L8,18.3 V5 Z M10,5.5 V18.8 L14,20.3 V6.8 Z M16,7 V20 L20,18.5 V5 Z"),
        new("trophy", "M7,2 H17 V8 C17,10.8 14.8,13 12,13 C9.2,13 7,10.8 7,8 Z M5,4 H7 V6 C5.9,6 5,6.9 5,8 C5,9.1 5.9,10 7,10 V12 C4.8,12 3,10.2 3,8 C3,5.8 4.8,4 7,4 Z M17,4 H19 C21.2,4 23,5.8 23,8 C23,10.2 21.2,12 19,12 V10 C20.1,10 21,9.1 21,8 C21,6.9 20.1,6 19,6 V4 Z M11,13 H13 V16 H16 V18 H8 V16 H11 Z"),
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
        BuiltInCategories.TravelId => "plane",
        BuiltInCategories.MoviesSeriesId => "clapper",
        BuiltInCategories.DesignId => "pen",
        BuiltInCategories.MythologyId => "temple",
        BuiltInCategories.ThrillerCrimeId => "magnifier",
        BuiltInCategories.BooksStoriesId => "bookmark",
        BuiltInCategories.AsmrId => "wave",
        BuiltInCategories.VlogsId => "camera",
        BuiltInCategories.AnimatedBackgroundsId => "image",
        BuiltInCategories.PodcastsId => "microphone",
        BuiltInCategories.ArtsId => "palette",
        BuiltInCategories.MagicTricksId => "wand",
        BuiltInCategories.AudiobooksId => "headphones",
        BuiltInCategories.PcConsolesId => "monitor",
        BuiltInCategories.RestorationRepairId => "wrench",
        _ => DefaultKey,
    };
}
