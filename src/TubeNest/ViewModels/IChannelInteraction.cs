namespace TubeNest.ViewModels;

/// <summary>
/// View-layer actions offered by a channel card or row. The shell implements this so the
/// channel item itself does not need to know about dialogs, the clipboard or the browser.
/// </summary>
public interface IChannelInteraction
{
    void Open(ChannelViewModel channel);

    void CopyUrl(ChannelViewModel channel);

    void Edit(ChannelViewModel channel);

    void ChangeCategory(ChannelViewModel channel);

    void ToggleFavorite(ChannelViewModel channel);

    void Delete(ChannelViewModel channel);

    void RefreshMetadata(ChannelViewModel channel);

    void MoveUp(ChannelViewModel channel);

    void MoveDown(ChannelViewModel channel);
}
