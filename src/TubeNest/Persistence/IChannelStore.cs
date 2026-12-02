using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Outcome of the most recent channel-library load, used to guard avatar cleanup.</summary>
public enum ChannelStoreLoadStatus
{
    /// <summary>The store is not a file store, or loading has not happened yet.</summary>
    Unknown,

    /// <summary>No library file existed (fresh profile).</summary>
    Missing,

    /// <summary>The file was read and parsed normally.</summary>
    Loaded,

    /// <summary>A file existed but could not be used and was backed up before starting empty.</summary>
    Recovered,

    /// <summary>A file existed but could not be read at all.</summary>
    Failed,
}

/// <summary>Loads and saves the channel library.</summary>
public interface IChannelStore
{
    /// <summary>
    /// Returns the stored channels, or <c>null</c> when no library file exists or it could not
    /// be read. An empty list means the file exists and contains no usable channel.
    /// </summary>
    IReadOnlyList<Channel>? Load();

    Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default);

    /// <summary>
    /// How the last <see cref="Load"/> ended. An unknown status is treated as unsafe by avatar
    /// cleanup, so a custom store cannot accidentally enable deletion.
    /// </summary>
    ChannelStoreLoadStatus LastLoadStatus => ChannelStoreLoadStatus.Unknown;
}
