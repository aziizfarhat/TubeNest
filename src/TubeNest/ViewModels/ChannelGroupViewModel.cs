namespace TubeNest.ViewModels;

/// <summary>
/// One section of the library. Every sort uses groups: a non-category sort produces a single group
/// without a header, while <c>Category</c> produces one section per category in sidebar order.
/// </summary>
public sealed class ChannelGroupViewModel
{
    public ChannelGroupViewModel(string title, IReadOnlyList<ChannelViewModel> channels)
    {
        Title = title ?? string.Empty;
        Channels = channels ?? throw new ArgumentNullException(nameof(channels));
    }

    /// <summary>Localized category name, or an empty string for the single ungrouped section.</summary>
    public string Title { get; }

    /// <summary>True when this group represents a category section.</summary>
    public bool ShowHeader => Title.Length > 0;

    public IReadOnlyList<ChannelViewModel> Channels { get; }
}
