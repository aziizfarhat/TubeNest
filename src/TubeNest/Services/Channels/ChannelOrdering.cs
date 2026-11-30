using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>
/// Pure projections of the library order. Every method returns a new sequence and never writes to
/// <see cref="Channel.SortOrder"/>, so switching back to <c>Personalized</c> restores the manual
/// order exactly. Ties always fall back to the custom rank and then to the stable channel id, so
/// repeated sorts cannot make the list flicker.
/// </summary>
public static class ChannelOrdering
{
    public static IReadOnlyList<Channel> Sort(IEnumerable<Channel> channels, ChannelSortOption option)
    {
        ArgumentNullException.ThrowIfNull(channels);

        return option switch
        {
            ChannelSortOption.NameAscending => SortByName(channels, descending: false),
            ChannelSortOption.NameDescending => SortByName(channels, descending: true),
            ChannelSortOption.HandleAscending => SortByHandle(channels, descending: false),
            ChannelSortOption.HandleDescending => SortByHandle(channels, descending: true),
            ChannelSortOption.DateAddedNewest => SortByDate(channels, newestFirst: true),
            ChannelSortOption.DateAddedOldest => SortByDate(channels, newestFirst: false),
            // Category sections are built by the shell; inside a section the order is name A–Z.
            ChannelSortOption.Category => SortByName(channels, descending: false),
            _ => SortPersonalized(channels),
        };
    }

    /// <summary>Custom rank, then stable id. Never depends on names, dates or categories.</summary>
    public static IReadOnlyList<Channel> SortPersonalized(IEnumerable<Channel> channels) =>
        channels
            .OrderBy(channel => channel.SortOrder)
            .ThenBy(channel => channel.Id)
            .ToList();

    public static IReadOnlyList<Channel> SortByName(IEnumerable<Channel> channels, bool descending)
    {
        var direction = descending ? -1 : 1;
        return channels
            .OrderBy(channel => channel, new TextComparer(
                channel => ChannelSearch.Normalize(channel.DisplayName),
                direction))
            .ToList();
    }

    /// <summary>
    /// Handle A–Z / Z–A. Channels without a handle are always last, in both directions; inside
    /// that tail the name is used only to keep the order readable.
    /// </summary>
    public static IReadOnlyList<Channel> SortByHandle(IEnumerable<Channel> channels, bool descending)
    {
        var direction = descending ? -1 : 1;
        return channels
            .OrderBy(channel => channel, new HandleComparer(direction))
            .ToList();
    }

    public static IReadOnlyList<Channel> SortByDate(IEnumerable<Channel> channels, bool newestFirst)
    {
        var direction = newestFirst ? -1 : 1;
        return channels
            .OrderBy(channel => channel, new DateComparer(direction))
            .ToList();
    }

    internal static string? HandleKey(Channel channel)
    {
        var handle = string.IsNullOrWhiteSpace(channel.Handle)
            ? channel.Metadata?.Handle
            : channel.Handle;

        if (string.IsNullOrWhiteSpace(handle))
        {
            return null;
        }

        var key = ChannelSearch.Normalize(handle);
        return key.TrimStart('@');
    }

    private static int CompareTieBreakers(Channel left, Channel right)
    {
        var rank = left.SortOrder.CompareTo(right.SortOrder);
        return rank != 0 ? rank : left.Id.CompareTo(right.Id);
    }

    private sealed class TextComparer(Func<Channel, string> keySelector, int direction) : IComparer<Channel>
    {
        public int Compare(Channel? x, Channel? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            var primary = string.CompareOrdinal(keySelector(x), keySelector(y)) * direction;
            return primary != 0 ? primary : CompareTieBreakers(x, y);
        }
    }

    private sealed class HandleComparer(int direction) : IComparer<Channel>
    {
        public int Compare(Channel? x, Channel? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            var left = HandleKey(x);
            var right = HandleKey(y);

            if (left is null || right is null)
            {
                if (left is not null)
                {
                    return -1;
                }

                if (right is not null)
                {
                    return 1;
                }

                // Missing handles stay last in both directions, ordered by name for readability.
                var missing = string.CompareOrdinal(
                    ChannelSearch.Normalize(x.DisplayName),
                    ChannelSearch.Normalize(y.DisplayName));
                return missing != 0 ? missing : CompareTieBreakers(x, y);
            }

            var primary = string.CompareOrdinal(left, right) * direction;
            return primary != 0 ? primary : CompareTieBreakers(x, y);
        }
    }

    private sealed class DateComparer(int direction) : IComparer<Channel>
    {
        public int Compare(Channel? x, Channel? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            var primary = x.DateAdded.CompareTo(y.DateAdded) * direction;
            return primary != 0 ? primary : CompareTieBreakers(x, y);
        }
    }
}
