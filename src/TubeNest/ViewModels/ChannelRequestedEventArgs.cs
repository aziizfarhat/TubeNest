namespace TubeNest.ViewModels;

/// <summary>Event arguments carrying the channel a command applies to.</summary>
public sealed class ChannelRequestedEventArgs : EventArgs
{
    public ChannelRequestedEventArgs(Guid channelId)
    {
        ChannelId = channelId;
    }

    public Guid ChannelId { get; }
}
