using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Channels;

/// <summary>
/// Guards avatar orphan sweeps so a failed or recovered channel load can never make every avatar
/// look unused. Startup avoids a deletion when the in-memory library still contains sample data:
/// those fictional channels are not a reason to remove real files from the user's data folder.
/// </summary>
public static class AvatarMaintenance
{
    /// <summary>True only when the channel file was absent or read normally.</summary>
    public static bool CanSweepAfterLoad(ChannelStoreLoadStatus status) =>
        status is ChannelStoreLoadStatus.Missing or ChannelStoreLoadStatus.Loaded;

    /// <summary>Startup sweep, skipped when the load was unsafe or sample channels are loaded.</summary>
    public static AvatarSweepResult SweepAtStartup(
        IChannelStore store,
        AvatarCache avatars,
        IReadOnlyList<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(avatars);
        ArgumentNullException.ThrowIfNull(channels);

        if (!CanSweepAfterLoad(store.LastLoadStatus) ||
            channels.Any(channel => channel.IsSample))
        {
            return AvatarSweepResult.Empty;
        }

        return avatars.SweepOrphans(channels.Select(channel => channel.ThumbnailPath));
    }

    /// <summary>
    /// Sweep after a successful import or restore. The caller passes the final in-memory library
    /// (including any protected sample channels), so every file still in use is kept.
    /// </summary>
    public static AvatarSweepResult SweepAfterImport(
        AvatarCache avatars,
        IEnumerable<Channel> finalChannels)
    {
        ArgumentNullException.ThrowIfNull(avatars);
        ArgumentNullException.ThrowIfNull(finalChannels);

        return avatars.SweepOrphans(finalChannels.Select(channel => channel.ThumbnailPath));
    }
}
