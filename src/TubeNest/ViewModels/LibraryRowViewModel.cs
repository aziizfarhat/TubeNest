namespace TubeNest.ViewModels;

/// <summary>
/// One virtualized line of the library. A row is either a category header or a small horizontal
/// slice of channels (one per row in list view, several per row in grid view). The shell binds a
/// single virtualizing ItemsControl to these rows, so a 2,000-channel library never creates
/// 2,000 controls at once.
/// </summary>
public sealed class LibraryRowViewModel
{
    private LibraryRowViewModel(string headerText, IReadOnlyList<ChannelViewModel> channels)
    {
        HeaderText = headerText;
        Channels = channels;
    }

    public static LibraryRowViewModel Header(string title) =>
        new(title ?? string.Empty, Array.Empty<ChannelViewModel>());

    public static LibraryRowViewModel ChannelsRow(IReadOnlyList<ChannelViewModel> channels) =>
        new(string.Empty, channels ?? throw new ArgumentNullException(nameof(channels)));

    /// <summary>True when this row renders a category heading instead of channel items.</summary>
    public bool IsHeader => Channels.Count == 0;

    public bool HasChannels => Channels.Count > 0;

    /// <summary>Localized category name for a header row; empty for a channel row.</summary>
    public string HeaderText { get; }

    /// <summary>Channels shown on this row. Empty for a header row.</summary>
    public IReadOnlyList<ChannelViewModel> Channels { get; }
}
