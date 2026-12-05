namespace TubeNest.Services.Icons;

/// <summary>One icon of the chrome set used outside category data.</summary>
/// <param name="Key">Stable key used by <c>controls:AppIcon</c> and <c>controls:AppPath</c>.</param>
/// <param name="PathData">SVG path data.</param>
/// <param name="MirrorInRtl">
/// True only for glyphs that carry reading-direction meaning. Media controls, brand marks,
/// check marks, stars, Search/Close, clocks, grips, menu dots, folders and symmetric symbols
/// keep their orientation in right-to-left languages.
/// </param>
public sealed record UiIconDefinition(string Key, string PathData, bool MirrorInRtl = false);

/// <summary>
/// The embedded chrome icon set. Keeping the path data here (instead of inline in XAML) gives
/// every icon one place to declare its right-to-left policy and one rendering path.
/// </summary>
public static class UiIcons
{
    public const string Filter = "filter";
    public const string Plus = "plus";
    public const string Settings = "settings";
    public const string Globe = "globe";
    public const string Info = "info";
    public const string Grid = "grid";
    public const string List = "list";
    public const string Sort = "sort";
    public const string Success = "success";
    public const string Warning = "warning";
    public const string Error = "error";
    public const string Close = "close";
    public const string Favorite = "favorite";
    public const string OpenPlay = "openPlay";
    public const string More = "more";
    public const string Check = "check";
    public const string Grip = "grip";
    public const string ChevronDown = "chevronDown";
    public const string ChevronRight = "chevronRight";
    public const string Minimize = "minimize";
    public const string Maximize = "maximize";
    public const string Restore = "restore";
    public const string WindowClose = "windowClose";

    /// <summary>
    /// Visible fallback painted by <c>AppIcon</c>/<c>AppPath</c> in release builds when a key is
    /// not in the catalog. Debug builds throw instead so a typo cannot ship as a blank slot.
    /// </summary>
    public const string Missing = "missing";

    private static readonly UiIconDefinition[] Definitions =
    {
        new(Filter, "M3,5 H21 L14,13 V20 L10,18 V13 Z"),
        new(Plus, "M7,2 H11 V7 H16 V11 H11 V16 H7 V11 H2 V7 H7 Z"),
        new(Settings, "M19.4,13 C19.4,12.7 19.4,12.4 19.4,12 C19.4,11.6 19.4,11.3 19.4,11 L21.5,9.4 C21.7,9.3 21.8,9 21.6,8.8 L19.6,5.4 C19.5,5.2 19.2,5.1 19,5.2 L16.5,6.2 C16,5.8 15.5,5.5 14.9,5.2 L14.5,2.6 C14.5,2.4 14.3,2.2 14.1,2.2 H10.1 C9.9,2.2 9.7,2.4 9.7,2.6 L9.3,5.2 C8.7,5.5 8.2,5.8 7.7,6.2 L5.2,5.2 C5,5.1 4.7,5.2 4.6,5.4 L2.6,8.8 C2.4,9 2.5,9.3 2.7,9.4 L4.8,11 C4.8,11.3 4.8,11.6 4.8,12 C4.8,12.4 4.8,12.7 4.8,13 L2.7,14.6 C2.5,14.7 2.4,15 2.6,15.2 L4.6,18.6 C4.7,18.8 5,18.9 5.2,18.8 L7.7,17.8 C8.2,18.2 8.7,18.5 9.3,18.8 L9.7,21.4 C9.7,21.6 9.9,21.8 10.1,21.8 H14.1 C14.3,21.8 14.5,21.6 14.5,21.4 L14.9,18.8 C15.5,18.5 16,18.2 16.5,17.8 L19,18.8 C19.2,18.9 19.5,18.8 19.6,18.6 L21.6,15.2 C21.8,15 21.7,14.7 21.5,14.6 Z M12,15.5 A3.5,3.5 0 1 0 12,8.5 A3.5,3.5 0 1 0 12,15.5 Z"),
        // A filled globe: outer ring, a vertical meridian ring and the equator. The
        // overlapping subpaths leave the dark cut-outs through the even-odd fill rule.
        new(Globe, "M8,0.75 A7.25,7.25 0 1 0 8,15.25 A7.25,7.25 0 1 0 8,0.75 Z M8,2.25 A5.75,5.75 0 1 1 8,13.75 A5.75,5.75 0 1 1 8,2.25 Z M8,1 A3.5,7 0 1 0 8,15 A3.5,7 0 1 0 8,1 Z M8,3 A1.9,5 0 1 1 8,13 A1.9,5 0 1 1 8,3 Z M2.3,7.4 H13.7 V8.6 H2.3 Z"),
        new(Info, "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M11,7 H13 V9 H11 Z M11,11 H13 V17 H11 Z"),
        new(Grid, "M2,2 H8 V8 H2 Z M11,2 H17 V8 H11 Z M2,11 H8 V17 H2 Z M11,11 H17 V17 H11 Z"),
        new(List, "M2,3 H17 V6 H2 Z M2,8.5 H17 V11.5 H2 Z M2,14 H17 V17 H2 Z"),
        new(Sort, "M2,3 H12 V5 H2 Z M2,8 H10 V10 H2 Z M2,13 H7 V15 H2 Z M14,3 V14 M11,11 L14,14 L17,11"),
        new(Success, "M1,7 L5,11 L13,2"),
        new(Warning, "M7,1 L13,13 L1,13 Z"),
        new(Error, "M8,1 A7,7 0 1 0 8,15 A7,7 0 1 0 8,1 M5,5 L11,11 M11,5 L5,11"),
        new(Close, "M1.2,0 L12,10.8 L10.8,12 L0,1.2 Z M10.8,0 L12,1.2 L1.2,12 L0,10.8 Z"),
        new(Favorite, "M10,0.5 L12.9,6.6 L19.6,7.5 L14.7,12.2 L16,18.9 L10,15.6 L4,18.9 L5.3,12.2 L0.4,7.5 L7.1,6.6 Z"),
        new(OpenPlay, "M4,2 L17,10 L4,18 Z"),
        new(More, "M2,7 C2,5.9 2.9,5 4,5 C5.1,5 6,5.9 6,7 C6,8.1 5.1,9 4,9 C2.9,9 2,8.1 2,7 Z M7,7 C7,5.9 7.9,5 9,5 C10.1,5 11,5.9 11,7 C11,8.1 10.1,9 9,9 C7.9,9 7,8.1 7,7 Z M12,7 C12,5.9 12.9,5 14,5 C15.1,5 16,5.9 16,7 C16,8.1 15.1,9 14,9 C12.9,9 12,8.1 12,7 Z"),
        new(Check, "M1,5 L4,8 L9,2"),
        new(Grip, "M3,3 H6 V5 H3 Z M9,3 H12 V5 H9 Z M3,7 H6 V9 H3 Z M9,7 H12 V9 H9 Z M3,11 H6 V13 H3 Z M9,11 H12 V13 H9 Z"),
        new(ChevronDown, "M2,4 L6,8 L10,4"),
        new(ChevronRight, "M5,2 L13,8 L5,14 L2,14 L9,8 L2,2 Z", MirrorInRtl: true),
        new(Minimize, "M0,0 H10 V1 H0 Z"),
        new(Maximize, "M2048 2048v-2048h-2048v2048h2048zM1843 1843h-1638v-1638h1638v1638z"),
        new(Restore, "M2048 410h-410v-410h-1638v1638h410v410h1638v-1638zM1434 1434h-1229v-1229h1229v1229zM1843 1843h-1229v-205h1024v-1024h205v1229z"),
        new(WindowClose, "M1169 1024l879 -879l-145 -145l-879 879l-879 -879l-145 145l879 879l-879 879l145 145l879 -879l879 879l145 -145z"),
        new(Missing, "M8,1 L15,14 H1 Z M7,5 H9 V10 H7 Z M7,11 H9 V13 H7 Z"),
    };

    private static readonly Dictionary<string, UiIconDefinition> ByKey =
        Definitions.ToDictionary(definition => definition.Key, StringComparer.Ordinal);

    /// <summary>Every chrome icon, in display order.</summary>
    public static IReadOnlyList<UiIconDefinition> All { get; } = Definitions;

    public static bool IsKnown(string? key) =>
        !string.IsNullOrWhiteSpace(key) && ByKey.ContainsKey(key);

    public static UiIconDefinition? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : ByKey.GetValueOrDefault(key);
}
