using Avalonia;
using TubeNest.Helpers;

namespace TubeNest.Tests;

/// <summary>
/// Pure drop geometry: where a dragged card would be inserted, how fast the scroll area should
/// auto-scroll, and when a neighbouring item may animate. No Avalonia controls are involved, so
/// wrapped rows, partial rows and large libraries are cheap to test.
/// </summary>
public class ChannelDropGeometryTests
{
    private static Rect[] Grid(int columns, int count, double width = 100, double height = 50, double gap = 10)
    {
        var slots = new Rect[count];
        for (var index = 0; index < count; index++)
        {
            var row = index / columns;
            var column = index % columns;
            slots[index] = new Rect(
                column * (width + gap),
                row * (height + gap),
                width,
                height);
        }

        return slots;
    }

    private static Rect[] List(int count, double width = 300, double height = 40, double gap = 8)
    {
        var slots = new Rect[count];
        for (var index = 0; index < count; index++)
        {
            slots[index] = new Rect(0, index * (height + gap), width, height);
        }

        return slots;
    }

    [Fact]
    public void A_grid_uses_the_row_first_and_then_the_horizontal_midpoints()
    {
        var slots = Grid(columns: 3, count: 8);

        Assert.Equal(0, ChannelDropIndex.Compute(slots, new Point(0, -10), 3));
        Assert.Equal(0, ChannelDropIndex.Compute(slots, new Point(10, 20), 3));
        Assert.Equal(1, ChannelDropIndex.Compute(slots, new Point(60, 20), 3));
        Assert.Equal(2, ChannelDropIndex.Compute(slots, new Point(170, 20), 3));
        Assert.Equal(3, ChannelDropIndex.Compute(slots, new Point(280, 20), 3));
        Assert.Equal(4, ChannelDropIndex.Compute(slots, new Point(120, 80), 3));
        Assert.Equal(6, ChannelDropIndex.Compute(slots, new Point(330, 80), 3));
    }

    [Fact]
    public void A_grid_handles_a_last_partial_row_and_empty_space_after_the_last_item()
    {
        var slots = Grid(columns: 3, count: 8);

        // Third row only has two cards; after the second centre the insertion point is the end.
        Assert.Equal(7, ChannelDropIndex.Compute(slots, new Point(120, 140), 3));
        Assert.Equal(8, ChannelDropIndex.Compute(slots, new Point(330, 140), 3));
        Assert.Equal(8, ChannelDropIndex.Compute(slots, new Point(120, 400), 3));
        Assert.Equal(6, ChannelDropIndex.Compute(slots, new Point(0, 140), 3));
    }

    [Fact]
    public void Every_grid_column_count_maps_centres_to_the_same_row_and_column_rules()
    {
        foreach (var columns in new[] { 1, 2, 4, 5 })
        {
            var slots = Grid(columns, count: 20);
            var rowStart = columns * 2;

            Assert.Equal(rowStart, ChannelDropIndex.Compute(slots, new Point(-1, 120), columns));

            // x = 160 is the centre of the second column. In a one-column grid there is no second
            // column, so being right of the single card means the next row's first slot.
            Assert.Equal(
                rowStart + 1,
                ChannelDropIndex.Compute(slots, new Point(160, 120), columns));
            Assert.Equal(
                rowStart + columns,
                ChannelDropIndex.Compute(slots, new Point(10_000, 120), columns));
        }
    }

    [Fact]
    public void A_list_uses_one_row_per_item_and_respects_the_first_and_last_slot()
    {
        var slots = List(count: 5);

        Assert.Equal(0, ChannelDropIndex.Compute(slots, new Point(10, -5), 1));
        Assert.Equal(0, ChannelDropIndex.Compute(slots, new Point(10, 10), 1));
        Assert.Equal(1, ChannelDropIndex.Compute(slots, new Point(10, 50), 1));
        Assert.Equal(3, ChannelDropIndex.Compute(slots, new Point(10, 150), 1));
        Assert.Equal(5, ChannelDropIndex.Compute(slots, new Point(10, 400), 1));
        Assert.Equal(2, ChannelDropIndex.Compute(slots, new Point(200, 60), 1));
    }

    [Fact]
    public void An_empty_row_has_a_single_insertion_slot()
    {
        Assert.Equal(0, ChannelDropIndex.Compute(Array.Empty<Rect>(), new Point(0, 0), 3));
        Assert.Equal(0, ChannelDropIndex.Compute(Array.Empty<Rect>(), new Point(0, 0), 1));
    }

    [Fact]
    public void Invalid_arguments_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ChannelDropIndex.Compute(null!, new Point(0, 0), 3));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChannelDropIndex.Compute(Grid(1, 2), new Point(0, 0), 0));
    }

    [Fact]
    public void Auto_scroll_speed_is_zero_in_the_middle_and_grows_towards_each_edge()
    {
        Assert.Equal(0, ChannelDropAutoScroll.Speed(200, 400, edge: 48, maxSpeed: 20));
        Assert.Equal(0, ChannelDropAutoScroll.Speed(200, 0, edge: 48, maxSpeed: 20));

        var justInsideTop = ChannelDropAutoScroll.Speed(40, 400, edge: 48, maxSpeed: 20);
        var atTop = ChannelDropAutoScroll.Speed(0, 400, edge: 48, maxSpeed: 20);
        Assert.True(atTop < 0);
        Assert.True(atTop < justInsideTop, "Scrolling must accelerate towards the top edge.");

        var justInsideBottom = ChannelDropAutoScroll.Speed(360, 400, edge: 48, maxSpeed: 20);
        var atBottom = ChannelDropAutoScroll.Speed(400, 400, edge: 48, maxSpeed: 20);
        Assert.True(atBottom > 0);
        Assert.True(atBottom > justInsideBottom, "Scrolling must accelerate towards the bottom edge.");
        Assert.True(atBottom <= 20);
        Assert.True(atTop >= -20);
    }

    [Fact]
    public void Shift_animation_skips_reduced_motion_and_large_jumps()
    {
        Assert.True(ChannelDropAnimation.ShouldAnimate(reducedMotion: false, dx: 250, dy: 168, maxDistance: 500));
        Assert.False(ChannelDropAnimation.ShouldAnimate(reducedMotion: true, dx: 10, dy: 10, maxDistance: 500));
        Assert.False(ChannelDropAnimation.ShouldAnimate(reducedMotion: false, dx: 0, dy: 0, maxDistance: 500));
        Assert.False(ChannelDropAnimation.ShouldAnimate(reducedMotion: false, dx: 600, dy: 0, maxDistance: 500));
        Assert.False(ChannelDropAnimation.ShouldAnimate(reducedMotion: false, dx: 0, dy: -600, maxDistance: 500));
    }
}
