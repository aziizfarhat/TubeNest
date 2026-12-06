using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>On-disk shape of <c>channels.json</c>.</summary>
/// <remarks>
/// Only user data is stored. Built-in categories keep their stable IDs; the category
/// <em>names</em> live in the application, never in this file. Channels without a category
/// are stored with a <c>null</c> id, which is the virtual "Uncategorized" filter.
/// </remarks>
public sealed class ChannelDocument
{
    public int SchemaVersion { get; set; } = ChannelStore.CurrentSchemaVersion;

    public List<Channel> Channels { get; set; } = new();

    public static ChannelDocument From(IReadOnlyList<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        // Development sample channels are in-memory only. Filtering here means every write path
        // (including SaveSnapshotAsync) can never promote fictional data to the real library.
        return new ChannelDocument
        {
            SchemaVersion = ChannelStore.CurrentSchemaVersion,
            Channels = channels.Where(channel => !channel.IsSample).ToList(),
        };
    }

    /// <summary>
    /// Captures a deep copy of the current library. Building this on the UI thread before a save
    /// is queued means a later edit can never change what an earlier write stores.
    /// </summary>
    public static ChannelDocument Capture(IReadOnlyList<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        return new ChannelDocument
        {
            SchemaVersion = ChannelStore.CurrentSchemaVersion,
            Channels = channels
                .Where(channel => !channel.IsSample)
                .Select(Clone)
                .ToList(),
        };
    }

    /// <summary>Deep-copies one channel, including its metadata, so snapshots never share state.</summary>
    public static Channel Clone(Channel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new Channel
        {
            Id = source.Id,
            ChannelId = source.ChannelId,
            Name = source.Name,
            Handle = source.Handle,
            Url = source.Url,
            Description = source.Description,
            ThumbnailPath = source.ThumbnailPath,
            IsAvatarAutomatic = source.IsAvatarAutomatic,
            CategoryId = source.CategoryId,
            IsFavorite = source.IsFavorite,
            SortOrder = source.SortOrder,
            DateAdded = source.DateAdded,
            CustomNotes = source.CustomNotes,
            Metadata = source.Metadata is null
                ? null
                : new ChannelMetadata
                {
                    ChannelId = source.Metadata.ChannelId,
                    Name = source.Metadata.Name,
                    Handle = source.Metadata.Handle,
                    Description = source.Metadata.Description,
                    AvatarUrl = source.Metadata.AvatarUrl,
                    CanonicalUrl = source.Metadata.CanonicalUrl,
                    RetrievedAt = source.Metadata.RetrievedAt,
                },
            IsSample = source.IsSample,
        };
    }

    /// <summary>
    /// Returns the channels that could be recovered, repairing the values that can be
    /// repaired instead of failing the whole file. Entries with no usable name or identity
    /// are dropped because they cannot be displayed or opened.
    /// </summary>
    public IReadOnlyList<Channel> ToChannels()
    {
        var result = new List<Channel>(Channels?.Count ?? 0);
        var seenIds = new HashSet<Guid>();

        foreach (var channel in Channels ?? Enumerable.Empty<Channel>())
        {
            if (channel is null)
            {
                continue;
            }

            Repair(channel, seenIds);

            if (HasIdentity(channel))
            {
                result.Add(channel);
            }
        }

        NormalizeRanks(result);
        return result;
    }

    /// <summary>
    /// Repairs the custom order after the individual entries have been recovered. The rank is the
    /// single global order shared by every view; duplicate or negative values are rewritten into
    /// 0..n-1 while keeping the order the user currently sees.
    /// </summary>
    private static void NormalizeRanks(IReadOnlyList<Channel> channels) =>
        ChannelRanking.Normalize(channels);

    private static void Repair(Channel channel, HashSet<Guid> seenIds)
    {
        // A missing or duplicated id breaks list identity and later lookups, so assign a
        // fresh one rather than dropping an otherwise usable channel.
        if (channel.Id == Guid.Empty || !seenIds.Add(channel.Id))
        {
            channel.Id = Guid.NewGuid();
            seenIds.Add(channel.Id);
        }

        channel.Name = Trim(channel.Name) ?? string.Empty;
        channel.ChannelId = Trim(channel.ChannelId);
        channel.Handle = Trim(channel.Handle);
        channel.Url = Trim(channel.Url) ?? string.Empty;
        channel.Description = Trim(channel.Description);
        channel.ThumbnailPath = Trim(channel.ThumbnailPath);
        channel.CustomNotes = Trim(channel.CustomNotes);

        if (channel.Metadata is not null)
        {
            channel.Metadata.ChannelId = Trim(channel.Metadata.ChannelId);
            channel.Metadata.Name = Trim(channel.Metadata.Name);
            channel.Metadata.Handle = Trim(channel.Metadata.Handle);
            channel.Metadata.Description = Trim(channel.Metadata.Description);
            channel.Metadata.AvatarUrl = Trim(channel.Metadata.AvatarUrl);
            channel.Metadata.CanonicalUrl = Trim(channel.Metadata.CanonicalUrl);
        }

        // An empty category id is the virtual "Uncategorized" bucket, not a category named "".
        channel.CategoryId = Trim(channel.CategoryId);

        // Reconstruct a canonical URL when it is missing but another stable identifier is
        // available. The URL is the fallback identity, so this makes the channel usable.
        if (channel.Url.Length == 0)
        {
            if (!string.IsNullOrEmpty(channel.ChannelId))
            {
                channel.Url = $"https://www.youtube.com/channel/{channel.ChannelId}";
            }
            else if (!string.IsNullOrEmpty(channel.Handle))
            {
                channel.Url = $"https://www.youtube.com/{channel.Handle}";
            }
        }
    }

    private static bool HasIdentity(Channel channel) =>
        !string.IsNullOrWhiteSpace(channel.Url) ||
        !string.IsNullOrWhiteSpace(channel.Handle) ||
        !string.IsNullOrWhiteSpace(channel.ChannelId) ||
        !string.IsNullOrWhiteSpace(channel.Name);

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
