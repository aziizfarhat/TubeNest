using TubeNest.Models;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

/// <summary>
/// The one shared definition of a drop slot: the dragged channel(s) are removed, the target slot
/// <c>k</c> is a position in the remaining visible cells, and the moved channel(s) land exactly at
/// <c>k</c>. Preview and completion both use this function.
/// </summary>
public class ChannelRankingSlotTests
{
    private static Channel[] CreateChannels(int count)
    {
        var channels = new Channel[count];
        for (var index = 0; index < count; index++)
        {
            channels[index] = TestData.CreateChannel(
                "Channel" + (char)('A' + index),
                sortOrder: index);
        }

        return channels;
    }

    private static string[] Names(IEnumerable<Channel> channels) =>
        channels
            .OrderBy(channel => channel.SortOrder)
            .ThenBy(channel => channel.Id)
            .Select(channel => channel.DisplayName)
            .ToArray();

    private static int IndexOf(IEnumerable<Channel> channels, Channel channel) =>
        channels
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Id)
            .Select((item, index) => (item, index))
            .Single(pair => pair.item.Id == channel.Id)
            .index;

    [Theory]
    [InlineData(1, 5)]
    [InlineData(7, 5)]
    [InlineData(0, 8)]
    [InlineData(8, 0)]
    public void The_owner_examples_land_on_the_previewed_slot(int from, int slot)
    {
        var channels = CreateChannels(9);
        var ids = channels.Select(channel => channel.Id).ToArray();
        var expected = channels.Select(channel => channel.DisplayName).ToList();
        var moved = expected[from];
        expected.RemoveAt(from);
        expected.Insert(slot, moved);

        var changed = ChannelRanking.MoveToSlot(channels, ids, new[] { channels[from].Id }, slot);

        Assert.True(changed || from == slot);
        Assert.Equal(slot, IndexOf(channels, channels[from]));
        Assert.Equal(expected, Names(channels));
    }

    [Fact]
    public void Every_source_and_slot_pair_lands_on_the_previewed_slot()
    {
        foreach (var count in Enumerable.Range(1, 9))
        {
            for (var from = 0; from < count; from++)
            {
                for (var slot = 0; slot < count; slot++)
                {
                    var channels = CreateChannels(count);
                    var ids = channels.Select(channel => channel.Id).ToArray();
                    var expected = channels.Select(channel => channel.DisplayName).ToList();
                    var movedName = expected[from];
                    expected.RemoveAt(from);
                    expected.Insert(slot, movedName);

                    ChannelRanking.MoveToSlot(channels, ids, new[] { channels[from].Id }, slot);

                    Assert.Equal(slot, IndexOf(channels, channels[from]));
                    Assert.Equal(expected, Names(channels));
                }
            }
        }
    }

    [Fact]
    public void A_filtered_view_permutes_only_the_visible_channels_and_keeps_hidden_relative_order()
    {
        var channels = CreateChannels(7);
        var visible = new[] { channels[0].Id, channels[2].Id, channels[3].Id, channels[6].Id };
        var hiddenBefore = channels
            .Where(channel => !visible.Contains(channel.Id))
            .OrderBy(channel => channel.SortOrder)
            .Select(channel => channel.DisplayName)
            .ToArray();

        for (var from = 0; from < visible.Length; from++)
        {
            for (var slot = 0; slot < visible.Length; slot++)
            {
                var fresh = CreateChannels(7);
                var freshVisible = new[] { fresh[0].Id, fresh[2].Id, fresh[3].Id, fresh[6].Id };
                var expected = fresh
                    .Where(channel => freshVisible.Contains(channel.Id))
                    .OrderBy(channel => channel.SortOrder)
                    .Select(channel => channel.DisplayName)
                    .ToList();
                var moved = expected[from];
                expected.RemoveAt(from);
                expected.Insert(slot, moved);

                var order = new[] { 0, 2, 3, 6 };
                ChannelRanking.MoveToSlot(fresh, freshVisible, new[] { fresh[order[from]].Id }, slot);

                Assert.Equal(
                    expected,
                    fresh
                        .Where(channel => freshVisible.Contains(channel.Id))
                        .OrderBy(channel => channel.SortOrder)
                        .Select(channel => channel.DisplayName));

                Assert.Equal(
                    hiddenBefore,
                    fresh
                        .Where(channel => !freshVisible.Contains(channel.Id))
                        .OrderBy(channel => channel.SortOrder)
                        .Select(channel => channel.DisplayName));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_group_lands_consecutively_at_the_slot_and_keeps_its_relative_order(int slot)
    {
        var channels = CreateChannels(6);
        var ids = channels.Select(channel => channel.Id).ToArray();
        var movedIds = new[] { channels[1].Id, channels[3].Id };
        var group = new[] { channels[1].DisplayName, channels[3].DisplayName };
        var expected = channels
            .Select(channel => channel.DisplayName)
            .Where(name => !group.Contains(name))
            .ToList();
        expected.InsertRange(slot, group);

        var changed = ChannelRanking.MoveToSlot(channels, ids, movedIds, slot);

        Assert.True(changed);
        Assert.Equal(expected, Names(channels));

        var positions = movedIds
            .Select(id => channels.Single(channel => channel.Id == id))
            .Select(channel => IndexOf(channels, channel))
            .OrderBy(index => index)
            .ToArray();
        Assert.Equal(slot, positions[0]);
        Assert.Equal(slot + 1, positions[1]);
    }

    [Fact]
    public void A_group_move_in_a_filtered_view_keeps_hidden_channels_in_place()
    {
        var channels = CreateChannels(8);
        var visible = new[] { channels[0].Id, channels[2].Id, channels[4].Id, channels[6].Id, channels[7].Id };
        var hidden = channels
            .Where(channel => !visible.Contains(channel.Id))
            .OrderBy(channel => channel.SortOrder)
            .Select(channel => channel.DisplayName)
            .ToArray();
        var movedIds = new[] { channels[2].Id, channels[6].Id };

        var changed = ChannelRanking.MoveToSlot(channels, visible, movedIds, slot: 3);

        Assert.True(changed);
        Assert.Equal(
            new[] { "ChannelA", "ChannelE", "ChannelH", "ChannelC", "ChannelG" },
            channels
                .Where(channel => visible.Contains(channel.Id))
                .OrderBy(channel => channel.SortOrder)
                .Select(channel => channel.DisplayName));
        Assert.Equal(
            hidden,
            channels
                .Where(channel => !visible.Contains(channel.Id))
                .OrderBy(channel => channel.SortOrder)
                .Select(channel => channel.DisplayName));
    }

    [Fact]
    public void Unknown_moved_ids_and_an_unchanged_order_are_rejected()
    {
        var channels = CreateChannels(4);
        var ids = channels.Select(channel => channel.Id).ToArray();
        var ranks = channels.Select(channel => channel.SortOrder).ToArray();

        Assert.False(ChannelRanking.MoveToSlot(channels, ids, new[] { Guid.NewGuid() }, 1));
        Assert.False(ChannelRanking.MoveToSlot(channels, ids, new[] { channels[1].Id }, 1));
        Assert.Equal(ranks, channels.Select(channel => channel.SortOrder));
    }
}
