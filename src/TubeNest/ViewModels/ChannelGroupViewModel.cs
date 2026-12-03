using Avalonia.Media;

namespace TubeNest.ViewModels;

/// <summary>
/// One section of the library. Every sort uses groups: a non-category sort produces a single group
/// without a header, while <c>Category</c> produces one section per category in sidebar order.
/// </summary>
public sealed class ChannelGroupViewModel
{
    public ChannelGroupViewModel(
        string title,
        IReadOnlyList<ChannelViewModel> channels,
        string? iconKey = null,
        bool isUncategorized = false)
    {
        Title = title ?? string.Empty;
        Channels = channels ?? throw new ArgumentNullException(nameof(channels));
        IconKey = iconKey;
        IsUncategorized = isUncategorized;
    }

    /// <summary>Localized category name, or an empty string for the single ungrouped section.</summary>
    public string Title { get; }

    /// <summary>True when this group represents a category section.</summary>
    public bool ShowHeader => Title.Length > 0;

    /// <summary>Stable icon key of the section, or <c>null</c> for the ungrouped section.</summary>
    public string? IconKey { get; }

    /// <summary>True when the section collects channels without a category.</summary>
    public bool IsUncategorized { get; }

    public Geometry? IconGeometry => CategoryVisuals.GetGeometry(IconKey);

    public bool HasIcon => IconKey is not null;

    public IReadOnlyList<ChannelViewModel> Channels { get; }
}
