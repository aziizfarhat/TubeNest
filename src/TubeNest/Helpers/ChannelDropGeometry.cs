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
    public static int Compute(
        IReadOnlyList<Rect> bounds,
        Point position,
        int columns,
        bool rightToLeft = false)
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
            var centre = bounds[index].X + (bounds[index].Width / 2);

            // In a mirrored grid the first item sits on the right, so the number of items before
            // the pointer is the number of centres to its right, not to its left.
            if (rightToLeft ? centre > position.X : centre < position.X)
            {
                offset++;
            }
        }

        return selected.Start + offset;
    }
}

/// <summary>
/// A uniform cell grid captured once at drag start. Pointer positions are mapped through this
/// geometry instead of hit-testing realized cards, so the ghost moving the layout can never feed
/// back into slot selection and make it flicker.
/// </summary>
/// <remarks>
/// A grid is described by its column count, cell size, pitch (cell plus gap) and the content-space
/// origin of the first cell. The list view is the one-column case. <see cref="ComputeSlot"/> clamps
/// to the valid range, appends below the last row and supports a hysteresis band around the
/// previous cell so a pointer resting on a boundary cannot oscillate.
/// </remarks>
public sealed class ChannelDropLayout
{
    private ChannelDropLayout(
        int columns,
        double cellWidth,
        double cellHeight,
        double pitchX,
        double pitchY,
        Point origin,
        bool rightToLeft)
    {
        Columns = Math.Max(1, columns);
        CellWidth = Math.Max(1, cellWidth);
        CellHeight = Math.Max(1, cellHeight);
        PitchX = Math.Max(CellWidth, pitchX);
        PitchY = Math.Max(CellHeight, pitchY);
        Origin = origin;
        RightToLeft = rightToLeft;
    }

    public int Columns { get; }

    public double CellWidth { get; }

    public double CellHeight { get; }

    public double PitchX { get; }

    public double PitchY { get; }

    public Point Origin { get; }

    /// <summary>True when the first column is drawn on the right and columns advance leftwards.</summary>
    public bool RightToLeft { get; }

    /// <summary>Creates a uniform grid layout directly, used by tests and by explicit geometry.</summary>
    public static ChannelDropLayout Create(
        int columns,
        double cellWidth,
        double cellHeight,
        double pitchX,
        double pitchY,
        Point origin,
        bool rightToLeft = false) =>
        new(columns, cellWidth, cellHeight, pitchX, pitchY, origin, rightToLeft);

    /// <summary>Builds a layout from the measured card and the gap carried by its margin.</summary>
    public static ChannelDropLayout Capture(
        int columns,
        Size cellSize,
        Thickness margin,
        int itemIndex,
        Point itemOrigin,
        bool rightToLeft = false)
    {
        columns = Math.Max(1, columns);
        var width = Math.Max(1, cellSize.Width);
        var height = Math.Max(1, cellSize.Height);
        var pitchX = width + Math.Max(0, margin.Right);
        var pitchY = height + Math.Max(0, margin.Bottom);
        var column = itemIndex % columns;
        var row = itemIndex / columns;
        var origin = new Point(
            rightToLeft
                ? itemOrigin.X + (column * pitchX)
                : itemOrigin.X - (column * pitchX),
            itemOrigin.Y - (row * pitchY));
        return new ChannelDropLayout(columns, width, height, pitchX, pitchY, origin, rightToLeft);
    }

    public ChannelDropLayout WithColumns(int columns) =>
        new(columns, CellWidth, CellHeight, PitchX, PitchY, Origin, RightToLeft);

    /// <summary>
    /// Maps <paramref name="pointer"/> (content coordinates) to a cell index in <c>0..cellCount-1</c>.
    /// Returns <c>-1</c> for an empty layout.
    /// </summary>
    public int ComputeSlot(
        Point pointer,
        int cellCount,
        int previousSlot = -1,
        double hysteresis = 0)
    {
        if (cellCount <= 0)
        {
            return -1;
        }

        var columns = Columns;
        var rows = (cellCount + columns - 1) / columns;
        var gapX = Math.Max(0, PitchX - CellWidth);
        var gapY = Math.Max(0, PitchY - CellHeight);
        var localX = pointer.X - Origin.X;
        var localY = pointer.Y - Origin.Y;

        // Anything clearly below the last row appends to the end of the sequence.
        var lastCellBottom = ((rows - 1) * PitchY) + CellHeight;
        if (localY > lastCellBottom + (gapY / 2))
        {
            return cellCount - 1;
        }

        var row = (int)Math.Floor((localY + (gapY / 2)) / PitchY);
        row = Math.Clamp(row, 0, rows - 1);

        // A column equal to Columns means "past the last column", i.e. the first cell of the
        // next row; the final clamp keeps a partial last row valid. In a mirrored grid the first
        // cell is the rightmost, so distance is measured rightwards from its centre.
        var column = RightToLeft
            ? (int)Math.Floor((((Origin.X + (CellWidth / 2)) - pointer.X) / PitchX) + 0.5)
            : (int)Math.Floor((localX + (gapX / 2)) / PitchX);
        column = Math.Clamp(column, 0, columns);

        var raw = Math.Clamp((row * columns) + column, 0, cellCount - 1);

        if (previousSlot < 0 || previousSlot >= cellCount || previousSlot == raw)
        {
            return raw;
        }

        // The previous cell, widened by the half-gap boundary and the requested dead zone. While
        // the pointer stays in that band the slot does not change, so border jitter is harmless.
        var previousColumn = previousSlot % columns;
        var previousRow = previousSlot / columns;
        var previousCentreX = RightToLeft
            ? Origin.X - (previousColumn * PitchX) + (CellWidth / 2)
            : Origin.X + (previousColumn * PitchX) + (CellWidth / 2);
        var left = previousCentreX - (CellWidth / 2) - (gapX / 2) - hysteresis;
        var right = previousCentreX + (CellWidth / 2) + (gapX / 2) + hysteresis;
        var top = Origin.Y + (previousRow * PitchY) - (gapY / 2) - hysteresis;
        var bottom = top + CellHeight + gapY + (2 * hysteresis);

        return pointer.X >= left &&
               pointer.X <= right &&
               pointer.Y >= top &&
               pointer.Y <= bottom
            ? previousSlot
            : raw;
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
