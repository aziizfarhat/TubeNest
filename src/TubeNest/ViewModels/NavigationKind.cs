namespace TubeNest.ViewModels;

/// <summary>Identifies what the sidebar selection filters on.</summary>
public enum NavigationKind
{
    /// <summary>Every channel in the library.</summary>
    AllChannels = 0,

    /// <summary>Favorite channels only.</summary>
    Favorites = 1,

    /// <summary>A single category. A <c>null</c> category ID means the virtual Uncategorized filter.</summary>
    Category = 2,
}
