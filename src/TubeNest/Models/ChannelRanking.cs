namespace TubeNest.Models;

/// <summary>
/// Manages <see cref="Channel.SortOrder"/> as one global custom rank shared by every view.
/// </summary>
/// <remarks>
/// The rank is the user's manual order. A view (All, Favorites, a category) shows the subset of
/// that single ranking that matches its filter, so switching between views never changes the
/// underlying order. Sorting by name, handle, date or category is a projection and never rewrites
/// the rank; only a drag-and-drop action or a new channel changes it.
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

    /// <summary>
    /// Reorders one channel relative to another inside the current view. Only the channels in
    /// <paramref name="visibleIds"/> are permuted; every other channel keeps its slot, so hidden
    /// channels retain their relative order and the single global ranking stays consistent. The
    /// resulting order is written as the dense sequence 0..n-1.
    /// </summary>
    /// <param name="channels">The whole library.</param>
    /// <param name="visibleIds">The real channels shown by the active filter.</param>
    /// <param name="movedId">The dragged channel.</param>
    /// <param name="targetId">The channel the dragged one is dropped on.</param>
    /// <param name="placeAfter">Drop below the target; otherwise above it.</param>
    /// <returns>
    /// <c>true</c> when the order changed; <c>false</c> for an unknown source or target, or a drop
    /// that leaves the visible sequence untouched.
    /// </returns>
    public static bool Reorder(
        IReadOnlyList<Channel> channels,
        IReadOnlyCollection<Guid> visibleIds,
        Guid movedId,
        Guid targetId,
        bool placeAfter)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(visibleIds);

        if (movedId == targetId)
        {
            return false;
        }

        var visibleSet = visibleIds as ISet<Guid> ?? new HashSet<Guid>(visibleIds);
        var ordered = channels
            .OrderBy(channel => channel.SortOrder)
            .ThenBy(channel => channel.Id)
            .ToList();

        var visibleSlots = new List<int>(visibleSet.Count);
        var visible = new List<Channel>(visibleSet.Count);
        for (var index = 0; index < ordered.Count; index++)
        {
            if (!visibleSet.Contains(ordered[index].Id))
            {
                continue;
            }

            visibleSlots.Add(index);
            visible.Add(ordered[index]);
        }

        var movedIndex = visible.FindIndex(channel => channel.Id == movedId);
        if (movedIndex < 0 || visible.All(channel => channel.Id != targetId))
        {
            return false;
        }

        var reordered = new List<Channel>(visible);
        var moved = reordered[movedIndex];
        reordered.RemoveAt(movedIndex);

        var adjustedTarget = reordered.FindIndex(channel => channel.Id == targetId);
        if (adjustedTarget < 0)
        {
            return false;
        }

        reordered.Insert(placeAfter ? adjustedTarget + 1 : adjustedTarget, moved);

        var changed = false;
        for (var index = 0; index < reordered.Count; index++)
        {
            if (visible[index].Id != reordered[index].Id)
            {
                changed = true;
                break;
            }
        }

        if (!changed)
        {
            return false;
        }

        // Put the permuted visible channels back into the slots they occupied, so hidden channels
        // never move and their relative order is preserved.
        for (var index = 0; index < visibleSlots.Count; index++)
        {
            ordered[visibleSlots[index]] = reordered[index];
        }

        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].SortOrder = index;
        }

        return true;
    }

    /// <summary>
    /// Moves one or more visible channels to slot <paramref name="slot"/>, where the slot is an
    /// index in the visible sequence with the moved channels removed. The moved channels keep
    /// their current relative visible order and land consecutively at that index. Hidden channels
    /// keep their rank slots, so their relative order never changes.
    /// </summary>
    /// <remarks>
    /// This is the single definition shared by the drag preview and the completed drop: the ghost
    /// sits at <paramref name="slot"/> in the remaining cells and the channels land exactly there.
    /// </remarks>
    /// <returns><c>true</c> when the rank changed; <c>false</c> for no moved channels or no change.</returns>
    public static bool MoveToSlot(
        IReadOnlyList<Channel> channels,
        IReadOnlyCollection<Guid> visibleIds,
        IReadOnlyCollection<Guid> movedIds,
        int slot)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(visibleIds);
        ArgumentNullException.ThrowIfNull(movedIds);

        if (movedIds.Count == 0)
        {
            return false;
        }

        var visibleSet = visibleIds as ISet<Guid> ?? new HashSet<Guid>(visibleIds);
        var movedSet = new HashSet<Guid>(movedIds);
        var ordered = channels
            .OrderBy(channel => channel.SortOrder)
            .ThenBy(channel => channel.Id)
            .ToList();

        var visibleSlots = new List<int>(visibleSet.Count);
        var visible = new List<Channel>(visibleSet.Count);
        for (var index = 0; index < ordered.Count; index++)
        {
            if (!visibleSet.Contains(ordered[index].Id))
            {
                continue;
            }

            visibleSlots.Add(index);
            visible.Add(ordered[index]);
        }

        var moved = visible.Where(channel => movedSet.Contains(channel.Id)).ToList();
        if (moved.Count == 0)
        {
            return false;
        }

        var rest = visible.Where(channel => !movedSet.Contains(channel.Id)).ToList();
        slot = Math.Clamp(slot, 0, rest.Count);

        var reordered = new List<Channel>(visible.Count);
        reordered.AddRange(rest.Take(slot));
        reordered.AddRange(moved);
        reordered.AddRange(rest.Skip(slot));

        return ApplyVisibleOrder(ordered, visibleSlots, visible, reordered);
    }

    private static bool ApplyVisibleOrder(
        List<Channel> ordered,
        List<int> visibleSlots,
        List<Channel> current,
        List<Channel> desired)
    {
        if (desired.Count != current.Count)
        {
            return false;
        }

        var changed = false;
        for (var index = 0; index < desired.Count; index++)
        {
            if (current[index].Id != desired[index].Id)
            {
                changed = true;
                break;
            }
        }

        if (!changed)
        {
            return false;
        }

        for (var index = 0; index < visibleSlots.Count; index++)
        {
            ordered[visibleSlots[index]] = desired[index];
        }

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
