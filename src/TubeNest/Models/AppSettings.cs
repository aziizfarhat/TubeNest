using TubeNest.Services.Themes;

namespace TubeNest.Models;

/// <summary>
/// User preferences persisted in <c>settings.json</c>. Values are sanitized when loaded, so a
/// hand-edited or partially corrupted file still produces a usable configuration.
/// </summary>
public sealed record AppSettings
{
    /// <summary>Fallback language code when the stored one is missing or not loaded.</summary>
    public const string DefaultLanguage = "en";

    /// <summary>Language code, validated against the embedded catalogs at startup.</summary>
    public string Language { get; init; } = DefaultLanguage;

    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>
    /// Accent override as <c>#RRGGBB</c>, or <c>null</c> for the theme default.
    /// Stored now; the accent picker is Phase 7.
    /// </summary>
    public string? AccentColor { get; init; }

    /// <summary>Presentation restored when the main window opens.</summary>
    public LibraryViewMode DefaultView { get; init; } = LibraryViewMode.Grid;

    /// <summary>Channel order restored when the main window opens.</summary>
    public ChannelSortOption SortOption { get; init; } = ChannelSortOption.Personalized;

    /// <summary>
    /// Category order restored when the main window opens. Existing profiles without the field
    /// fall back to the manual drag-and-drop order.
    /// </summary>
    public CategorySortOption CategorySort { get; init; } = CategorySortOption.Personalized;

    /// <summary>Preferred card size. Stored now; adjustable in Phase 7.</summary>
    public CardSize CardSize { get; init; } = CardSize.Medium;
}
