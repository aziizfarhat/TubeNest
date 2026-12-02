namespace TubeNest.Models;

/// <summary>How the sidebar and category pickers order categories.</summary>
public enum CategorySortOption
{
    /// <summary>The manual drag-and-drop order persisted by the category catalog.</summary>
    Personalized,

    /// <summary>Displayed (localized) name from A to Z.</summary>
    NameAscending,

    /// <summary>Displayed (localized) name from Z to A.</summary>
    NameDescending,
}
