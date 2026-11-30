namespace TubeNest.Models;

/// <summary>
/// Manages <see cref="Channel.SortOrder"/> as one global custom rank shared by every view.
/// </summary>
/// <remarks>
/// The rank is the user's manual order. A view (All, Favorites, a category) shows the subset of
/// that single ranking that matches its filter, so switching between views never changes the
/// underlying order. Sorting by name, handle, date or category is a projection and never rewrites
/// the rank; only a future drag-and-drop action (Phase 6b) or a new channel changes it.
/// </remarks>
public static class ChannelRanking
{
    /// <summary>
    /// Repairs duplicate or negative ranks into the dense sequence 0..n-1, preserving the order
    /// the user currently sees (rank, then display name, then id). Returns <c>true</c> when a
    /// repair was needed. Distinct existing ranks are kept as they are, so a migrated file keeps
    /// its exact number scale.
    /// </summary>
    public static bool Normalize(IReadOnlyList<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        if (channels.Count == 0)
        {
            return false;
        }

        var seen = new HashSet<int>();
        var needsRepair = false;
        foreach (var channel in channels)
        {
            if (channel.SortOrder < 0 || !seen.Add(channel.SortOrder))
            {
                needsRepair = true;
                break;
            }
        }

        if (!needsRepair)
        {
            return false;
        }

        var ordered = channels
            .OrderBy(channel => channel.SortOrder)
            .ThenBy(channel => channel.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(channel => channel.Id)
            .ToList();

        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].SortOrder = index;
        }

        return true;
    }

    /// <summary>The rank for a channel appended at the end of the custom order.</summary>
    public static int NextRank(IEnumerable<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        var any = false;
        var highest = int.MinValue;
        foreach (var channel in channels)
        {
            any = true;
            if (channel.SortOrder > highest)
            {
                highest = channel.SortOrder;
            }
        }

        return any ? highest + 1 : 0;
    }
}
