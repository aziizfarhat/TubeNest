using Avalonia;

namespace TubeNest.Helpers;

/// <summary>
/// Pure insertion-index geometry for channel drag-and-drop. The shell feeds in the on-screen
/// bounds of the visible cards (or rows) and the pointer position; the result is the gap between
/// two items where the dragged channel would land. Keeping this math free of controls makes the
/// wrapped-grid, partial-row and list cases cheap to test and impossible to skew with a stale
/// drop indicator.
/// </summary>
public static class ChannelDropIndex
{
    /// <summary>
    /// Returns an insertion index in <c>0..bounds.Count</c> for <paramref name="position"/>.
    /// </summary>
    /// <remarks>
    /// A grid reads the vertical band first: the row whose bounds contain the pointer wins, a
    /// pointer above the first row clamps to row zero, a pointer below the last row appends to the
    /// end, and a pointer in the gap between rows snaps to the nearest row. Inside the chosen row
    /// the index is the number of card centres strictly left of the pointer, so a wrapped row and
    /// a last partial row both fall out of the same rule. List view is the one-column case.
    /// </remarks>
    public static int Compute(IReadOnlyList<Rect> bounds, Point position, int columns)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);

        if (bounds.Count == 0)
        {
            return 0;
        }

        var rowCount = (bounds.Count + columns - 1) / columns;
        var rows = new (int Start, int Length, double Top, double Bottom)[rowCount];
        for (var row = 0; row < rowCount; row++)
        {
            var start = row * columns;
            var length = Math.Min(columns, bounds.Count - start);
            var top = double.PositiveInfinity;
            var bottom = double.NegativeInfinity;
            for (var index = start; index < start + length; index++)
            {
                top = Math.Min(top, bounds[index].Top);
                bottom = Math.Max(bottom, bounds[index].Bottom);
            }

            rows[row] = (start, length, top, bottom);
        }

        // Anything below the last row is an append, even when the pointer is horizontally over a
        // card from that row. This is the "empty space after the list" case.
        if (position.Y > rows[^1].Bottom)
        {
            return bounds.Count;
        }

        if (position.Y < rows[0].Top)
        {
            return 0;
        }

        var rowIndex = rows.Length - 1;
        for (var row = 0; row < rows.Length; row++)
        {
            if (position.Y <= rows[row].Bottom)
            {
                rowIndex = row;
                break;
            }
        }

        // Snap within a gap to the closest row instead of always preferring the upper one.
        if (rowIndex > 0 && position.Y < rows[rowIndex].Top)
        {
            var aboveDistance = position.Y - rows[rowIndex - 1].Bottom;
            var belowDistance = rows[rowIndex].Top - position.Y;
            if (aboveDistance < belowDistance)
            {
                rowIndex--;
            }
        }

        var selected = rows[rowIndex];
        var offset = 0;
        for (var index = selected.Start; index < selected.Start + selected.Length; index++)
        {
            if (bounds[index].X + (bounds[index].Width / 2) < position.X)
            {
                offset++;
            }
        }

        return selected.Start + offset;
    }
}

/// <summary>
/// Auto-scroll speed for a drag near the top or bottom edge of the library viewport. The speed is
/// zero in the middle, ramps linearly across the edge band and is clamped to
/// <paramref name="maxSpeed"/>, so the centre of the list is quiet and the very edge is fast.
/// </summary>
public static class ChannelDropAutoScroll
{
    /// <summary>
    /// Returns a signed pixels-per-tick speed: negative scrolls up, positive scrolls down, zero
    /// means the pointer is outside both edge bands.
    /// </summary>
    public static double Speed(double pointerY, double viewportHeight, double edge, double maxSpeed)
    {
        if (viewportHeight <= 0 || edge <= 0 || maxSpeed <= 0)
        {
            return 0;
        }

        edge = Math.Min(edge, viewportHeight / 2);

        if (pointerY < edge)
        {
            var strength = Math.Clamp((edge - pointerY) / edge, 0, 1);
            return -maxSpeed * strength;
        }

        var bottomEdge = viewportHeight - edge;
        if (pointerY > bottomEdge)
        {
            var strength = Math.Clamp((pointerY - bottomEdge) / edge, 0, 1);
            return maxSpeed * strength;
        }

        return 0;
    }
}

/// <summary>
/// Decides whether a neighbouring channel may slide into its new slot. Reduced motion always
/// wins, and an item that would travel further than <paramref name="maxDistance"/> snaps instead
/// so a wrapped row never sweeps a card across the whole viewport.
/// </summary>
public static class ChannelDropAnimation
{
    public static bool ShouldAnimate(bool reducedMotion, double dx, double dy, double maxDistance)
    {
        if (reducedMotion || maxDistance <= 0)
        {
            return false;
        }

        var distanceSquared = (dx * dx) + (dy * dy);
        return distanceSquared > 0 && distanceSquared <= maxDistance * maxDistance;
    }
}
