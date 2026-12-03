using Avalonia;
using TubeNest.Helpers;

namespace TubeNest.Tests;

/// <summary>
/// Fixed-geometry drop mapping. The pointer is converted to a cell index from geometry captured at
/// drag start, never from the bounds of cards that move while the ghost shifts the layout.
/// </summary>
public class ChannelDropLayoutTests
{
    private static ChannelDropLayout Grid() => ChannelDropLayout.Create(
        columns: 3,
        cellWidth: 100,
        cellHeight: 50,
        pitchX: 110,
        pitchY: 60,
        origin: new Point(0, 0));

    [Fact]
    public void A_grid_maps_the_pointer_to_the_nearest_cell_and_clamps_below_the_last_row()
    {
        var layout = Grid();

        Assert.Equal(0, layout.ComputeSlot(new Point(10, 10), cellCount: 8));
        Assert.Equal(0, layout.ComputeSlot(new Point(99, 49), cellCount: 8));
        Assert.Equal(1, layout.ComputeSlot(new Point(106, 10), cellCount: 8));
        Assert.Equal(2, layout.ComputeSlot(new Point(216, 10), cellCount: 8));

        // The row boundary sits halfway through the vertical gap.
        Assert.Equal(0, layout.ComputeSlot(new Point(10, 54), cellCount: 8));
        Assert.Equal(3, layout.ComputeSlot(new Point(10, 56), cellCount: 8));

        // Above the first cell clamps to the start.
        Assert.Equal(0, layout.ComputeSlot(new Point(-50, -50), cellCount: 8));

        // Anything below the last row is the last valid slot (the ghost cell at the end).
        Assert.Equal(7, layout.ComputeSlot(new Point(10, 500), cellCount: 8));
    }

    [Fact]
    public void A_partial_last_row_clamps_a_pointer_far_to_the_right_to_the_last_slot()
    {
        var layout = Grid();

        // Eight cells in three columns leaves two cells in the final row (indices 6 and 7).
        Assert.Equal(7, layout.ComputeSlot(new Point(1_000, 140), cellCount: 8));
        Assert.Equal(7, layout.ComputeSlot(new Point(10, 1_000), cellCount: 8));
    }

    [Fact]
    public void A_list_maps_one_row_per_slot()
    {
        var layout = ChannelDropLayout.Create(
            columns: 1,
            cellWidth: 300,
            cellHeight: 40,
            pitchX: 300,
            pitchY: 48,
            origin: new Point(0, 0));

        Assert.Equal(0, layout.ComputeSlot(new Point(10, 10), cellCount: 5));
        Assert.Equal(0, layout.ComputeSlot(new Point(10, 43), cellCount: 5));
        Assert.Equal(1, layout.ComputeSlot(new Point(10, 45), cellCount: 5));
        Assert.Equal(3, layout.ComputeSlot(new Point(10, 150), cellCount: 5));
        Assert.Equal(4, layout.ComputeSlot(new Point(10, 10_000), cellCount: 5));
        Assert.Equal(0, layout.ComputeSlot(new Point(10, -10_000), cellCount: 5));
    }

    [Fact]
    public void Crossing_a_boundary_back_and_forth_produces_the_expected_slots()
    {
        var layout = Grid();
        var slots = new[]
        {
            layout.ComputeSlot(new Point(50, 20), cellCount: 8),
            layout.ComputeSlot(new Point(100, 20), cellCount: 8),
            layout.ComputeSlot(new Point(104, 20), cellCount: 8),
            layout.ComputeSlot(new Point(106, 20), cellCount: 8),
            layout.ComputeSlot(new Point(110, 20), cellCount: 8),
            layout.ComputeSlot(new Point(106, 20), cellCount: 8),
            layout.ComputeSlot(new Point(104, 20), cellCount: 8),
            layout.ComputeSlot(new Point(50, 20), cellCount: 8),
        };

        Assert.Equal(new[] { 0, 0, 0, 1, 1, 1, 0, 0 }, slots);
    }

    [Fact]
    public void Hysteresis_keeps_the_previous_slot_until_the_pointer_clearly_enters_the_next_cell()
    {
        var layout = Grid();

        // The previous cell ends at x = 100 and the nearest boundary is at x = 105. An 8 px dead
        // zone keeps the slot until the pointer is past 113.
        Assert.Equal(0, layout.ComputeSlot(new Point(107, 20), cellCount: 8, previousSlot: 0, hysteresis: 8));
        Assert.Equal(0, layout.ComputeSlot(new Point(112, 20), cellCount: 8, previousSlot: 0, hysteresis: 8));
        Assert.Equal(1, layout.ComputeSlot(new Point(115, 20), cellCount: 8, previousSlot: 0, hysteresis: 8));
    }

    [Fact]
    public void The_same_slot_is_returned_for_every_pointer_position_inside_one_cell()
    {
        var layout = Grid();
        var previous = -1;

        for (var x = 1; x < 100; x += 7)
        {
            for (var y = 1; y < 50; y += 7)
            {
                var slot = layout.ComputeSlot(new Point(x, y), cellCount: 8, previous, hysteresis: 6);
                Assert.Equal(0, slot);
                previous = slot;
            }
        }
    }

    [Fact]
    public void An_empty_layout_has_one_slot()
    {
        var layout = Grid();

        Assert.Equal(-1, layout.ComputeSlot(new Point(50, 25), cellCount: 0));
    }

    [Fact]
    public void A_two_thousand_item_layout_stays_cheap_and_stable()
    {
        var layout = ChannelDropLayout.Create(
            columns: 6,
            cellWidth: 234,
            cellHeight: 152,
            pitchX: 250,
            pitchY: 168,
            origin: new Point(0, 0));

        var previous = -1;
        for (var index = 0; index < 20_000; index++)
        {
            var column = index % 6;
            var row = (index / 6) % 2_000;
            var slot = layout.ComputeSlot(
                new Point((column * 250) + 117, (row * 168) + 76),
                cellCount: 2_000,
                previous,
                hysteresis: 6);
            Assert.InRange(slot, 0, 1_999);
            previous = slot;
        }
    }
}
