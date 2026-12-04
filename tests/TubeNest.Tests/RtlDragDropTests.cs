using Avalonia;
using TubeNest.Helpers;

namespace TubeNest.Tests;

/// <summary>
/// Right-to-left drop geometry. In a mirrored grid the first item sits on the right edge and
/// columns advance leftwards, so the insertion index is the number of card centres to the right
/// of the pointer. These tests mirror the pure LTR cases and prove the flag changes the result.
/// </summary>
public class RtlDragDropTests
{
    private const double CardWidth = 100;
    private const double CardHeight = 50;
    private const double Gap = 10;

    /// <summary>Bounds of a mirrored wrapped grid whose first column is the rightmost.</summary>
    private static Rect[] MirroredGrid(int columns, int count)
    {
        var containerWidth = (columns * CardWidth) + ((columns - 1) * Gap);
        var slots = new Rect[count];
        for (var index = 0; index < count; index++)
        {
            var row = index / columns;
            var column = index % columns;
            slots[index] = new Rect(
                containerWidth - CardWidth - (column * (CardWidth + Gap)),
                row * (CardHeight + Gap),
                CardWidth,
                CardHeight);
        }

        return slots;
    }

    [Fact]
    public void Every_mirrored_card_centre_maps_to_its_own_index()
    {
        foreach (var columns in new[] { 1, 2, 3, 4, 5 })
        {
            var slots = MirroredGrid(columns, count: 20);

            for (var index = 0; index < slots.Length; index++)
            {
                var centre = slots[index].Center;
                Assert.Equal(
                    index,
                    ChannelDropIndex.Compute(slots, centre, columns, rightToLeft: true));
            }
        }
    }

    [Fact]
    public void The_mirrored_grid_prepends_at_the_right_edge_and_appends_at_the_left_edge()
    {
        var slots = MirroredGrid(columns: 3, count: 8);

        Assert.Equal(0, ChannelDropIndex.Compute(slots, new Point(10_000, 20), 3, true));
        Assert.Equal(3, ChannelDropIndex.Compute(slots, new Point(-10_000, 20), 3, true));
        Assert.Equal(6, ChannelDropIndex.Compute(slots, new Point(10_000, 140), 3, true));
        Assert.Equal(8, ChannelDropIndex.Compute(slots, new Point(-10_000, 140), 3, true));
        Assert.Equal(8, ChannelDropIndex.Compute(slots, new Point(0, 10_000), 3, true));
    }

    [Fact]
    public void The_same_bounds_give_the_opposite_order_without_the_flag()
    {
        var slots = MirroredGrid(columns: 3, count: 8);
        var rightmost = slots[0].Center;

        Assert.Equal(0, ChannelDropIndex.Compute(slots, rightmost, 3, rightToLeft: true));
        Assert.Equal(2, ChannelDropIndex.Compute(slots, rightmost, 3, rightToLeft: false));
    }

    [Fact]
    public void A_mirrored_layout_maps_every_cell_centre_and_clamps_at_both_ends()
    {
        var layout = ChannelDropLayout.Create(
            columns: 3,
            cellWidth: CardWidth,
            cellHeight: CardHeight,
            pitchX: CardWidth + Gap,
            pitchY: CardHeight + Gap,
            origin: new Point(500, 0),
            rightToLeft: true);

        // Cell c spans [500 - 110c, 600 - 110c]; its centre is 550 - 110c.
        Assert.Equal(0, layout.ComputeSlot(new Point(550, 20), cellCount: 8));
        Assert.Equal(1, layout.ComputeSlot(new Point(440, 20), cellCount: 8));
        Assert.Equal(2, layout.ComputeSlot(new Point(330, 20), cellCount: 8));
        Assert.Equal(3, layout.ComputeSlot(new Point(550, 80), cellCount: 8));
        Assert.Equal(5, layout.ComputeSlot(new Point(330, 80), cellCount: 8));
        Assert.Equal(0, layout.ComputeSlot(new Point(10_000, 20), cellCount: 8));
        Assert.Equal(7, layout.ComputeSlot(new Point(-10_000, 500), cellCount: 8));
        Assert.True(layout.RightToLeft);
    }

    [Fact]
    public void Capturing_a_mirrored_layout_rebuilds_the_right_to_left_origin()
    {
        var layout = ChannelDropLayout.Capture(
            columns: 3,
            cellSize: new Size(CardWidth, CardHeight),
            margin: new Thickness(0, 0, Gap, Gap),
            itemIndex: 4,
            itemOrigin: new Point(390, 60),
            rightToLeft: true);

        Assert.True(layout.RightToLeft);
        Assert.Equal(500, layout.Origin.X, precision: 6);
        Assert.Equal(0, layout.Origin.Y, precision: 6);
        Assert.True(layout.WithColumns(2).RightToLeft);
    }

    [Fact]
    public void Hysteresis_keeps_the_previous_mirrored_cell_until_the_pointer_clearly_leaves()
    {
        var layout = ChannelDropLayout.Create(
            columns: 3,
            cellWidth: CardWidth,
            cellHeight: CardHeight,
            pitchX: CardWidth + Gap,
            pitchY: CardHeight + Gap,
            origin: new Point(500, 0),
            rightToLeft: true);

        // Cell 0 spans [500, 600] and the midpoint with cell 1 is x = 495. A 10 px dead zone
        // keeps slot 0 until the pointer is left of 485.
        Assert.Equal(0, layout.ComputeSlot(new Point(492, 20), cellCount: 8, previousSlot: 0, hysteresis: 10));
        Assert.Equal(0, layout.ComputeSlot(new Point(486, 20), cellCount: 8, previousSlot: 0, hysteresis: 10));
        Assert.Equal(1, layout.ComputeSlot(new Point(480, 20), cellCount: 8, previousSlot: 0, hysteresis: 10));
    }
}
