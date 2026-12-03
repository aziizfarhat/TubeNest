using Avalonia.Media;
using TubeNest.Helpers;

namespace TubeNest.ViewModels;

/// <summary>
/// One virtualized line of the library. A row is either a category header or a small horizontal
/// slice of channels (one per row in list view, several per row in grid view). The shell binds a
/// single virtualizing ItemsControl to these rows, so a 2,000-channel library never creates
/// 2,000 controls at once.
/// </summary>
public sealed class LibraryRowViewModel
{
    private LibraryRowViewModel(
        string headerText,
        IReadOnlyList<ChannelViewModel> channels,
        string? iconKey)
    {
        HeaderText = headerText;
        Channels = channels;
        IconKey = iconKey;
    }

    public static LibraryRowViewModel Header(string title, string? iconKey = null) =>
        new(title ?? string.Empty, Array.Empty<ChannelViewModel>(), iconKey);

    public static LibraryRowViewModel ChannelsRow(IReadOnlyList<ChannelViewModel> channels) =>
        new(string.Empty, channels ?? throw new ArgumentNullException(nameof(channels)), null);

    /// <summary>True when this row renders a category heading instead of channel items.</summary>
    public bool IsHeader => Channels.Count == 0;

    public bool HasChannels => Channels.Count > 0;

    /// <summary>Localized category name for a header row; empty for a channel row.</summary>
    public string HeaderText { get; }

    /// <summary>Layout direction of the header text, which may be an Arabic category name.</summary>
    public FlowDirection HeaderFlowDirection => TextDirection.FlowDirectionFor(HeaderText);

    /// <summary>Stable icon key for a header row, or <c>null</c>.</summary>
    public string? IconKey { get; }

    public Geometry? IconGeometry => CategoryVisuals.GetGeometry(IconKey);

    public bool HasIcon => IconKey is not null;

    /// <summary>Channels shown on this row. Empty for a header row.</summary>
    public IReadOnlyList<ChannelViewModel> Channels { get; }
}
