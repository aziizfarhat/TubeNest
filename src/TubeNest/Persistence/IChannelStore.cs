using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Loads and saves the channel library.</summary>
public interface IChannelStore
{
    /// <summary>
    /// Returns the stored channels, or <c>null</c> when no library file exists or it could not
    /// be read. An empty list means the file exists and contains no usable channel.
    /// </summary>
    IReadOnlyList<Channel>? Load();

    Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default);
}
