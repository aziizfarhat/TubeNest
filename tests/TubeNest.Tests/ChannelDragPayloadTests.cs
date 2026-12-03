using Avalonia.Input;
using TubeNest.Helpers;

namespace TubeNest.Tests;

/// <summary>
/// The one private drag payload shared by single- and multi-item channel drags. It must preserve
/// visible order, ignore malformed and duplicate entries, and never expose a partial value.
/// </summary>
public class ChannelDragPayloadTests
{
    [Fact]
    public void A_payload_round_trips_the_selected_ids_in_order_without_duplicates()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var data = ChannelDragPayload.Create(new[] { first, second, first });

        Assert.True(ChannelDragPayload.TryRead(data, out var ids));
        Assert.Equal(new[] { first, second }, ids);
    }

    [Fact]
    public void Malformed_entries_are_ignored_and_duplicates_collapse_to_the_first_position()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(
            ChannelDragPayload.Format,
            $"not-a-guid\n{first:D}\n{first:D}\n{second:D}\n\n"));

        Assert.True(ChannelDragPayload.TryRead(data, out var ids));
        Assert.Equal(new[] { first, second }, ids);
    }

    [Fact]
    public void A_missing_or_empty_payload_is_safe()
    {
        Assert.False(ChannelDragPayload.TryRead(new DataTransfer(), out var missing));
        Assert.Empty(missing);

        var empty = new DataTransfer();
        empty.Add(DataTransferItem.Create(ChannelDragPayload.Format, "  \n\n"));
        Assert.False(ChannelDragPayload.TryRead(empty, out var ids));
        Assert.Empty(ids);
    }

    [Fact]
    public void Single_item_drags_use_the_same_payload_shape()
    {
        var id = Guid.NewGuid();
        var data = ChannelDragPayload.Create(new[] { id });

        Assert.True(ChannelDragPayload.TryRead(data, out var ids));
        Assert.Equal(new[] { id }, ids);
    }
}
