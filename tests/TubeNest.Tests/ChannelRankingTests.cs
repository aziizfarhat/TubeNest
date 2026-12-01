using TubeNest.Models;

namespace TubeNest.Tests;

public class ChannelRankingTests
{
    private static Channel Ranked(string name, int rank, Guid? id = null)
    {
        var channel = TestData.CreateChannel(name, sortOrder: rank);
        if (id is not null)
        {
            channel.Id = id.Value;
        }

        return channel;
    }

    [Fact]
    public void Distinct_non_negative_ranks_are_left_alone()
    {
        var channels = new[] { Ranked("Alpha", 0), Ranked("Beta", 5), Ranked("Gamma", 10) };

        var repaired = ChannelRanking.Normalize(channels);

        Assert.False(repaired);
        Assert.Equal(new[] { 0, 5, 10 }, channels.Select(channel => channel.SortOrder));
    }

    [Fact]
    public void Duplicate_ranks_become_a_dense_sequence_that_keeps_the_visible_order()
    {
        var channels = new[]
        {
            Ranked("Charlie", 0),
            Ranked("Alpha", 0),
            Ranked("Bravo", 0),
        };

        var repaired = ChannelRanking.Normalize(channels);

        Assert.True(repaired);
        Assert.Equal(
            new[] { "Alpha", "Bravo", "Charlie" },
            channels.OrderBy(channel => channel.SortOrder).Select(channel => channel.DisplayName));
        Assert.Equal(new[] { 0, 1, 2 }, channels.OrderBy(channel => channel.SortOrder).Select(c => c.SortOrder));
    }

    [Fact]
    public void Negative_ranks_are_repaired_and_distinct_values_keep_their_relative_order()
    {
        var channels = new[] { Ranked("Bravo", -1), Ranked("Alpha", -3), Ranked("Charlie", -2) };

        var repaired = ChannelRanking.Normalize(channels);

        Assert.True(repaired);
        Assert.Equal(
            new[] { "Alpha", "Charlie", "Bravo" },
            channels.OrderBy(channel => channel.SortOrder).Select(channel => channel.DisplayName));
        Assert.Equal(new[] { 0, 1, 2 }, channels.OrderBy(channel => channel.SortOrder).Select(c => c.SortOrder));
    }

    [Fact]
    public void Equal_ranks_and_equal_names_are_separated_by_the_stable_id()
    {
        var first = Ranked("Same", 0, new Guid("00000000-0000-0000-0000-000000000001"));
        var second = Ranked("Same", 0, new Guid("00000000-0000-0000-0000-000000000002"));

        ChannelRanking.Normalize(new[] { second, first });

        Assert.Equal(0, first.SortOrder);
        Assert.Equal(1, second.SortOrder);
    }

    [Fact]
    public void An_empty_library_needs_no_repair()
    {
        Assert.False(ChannelRanking.Normalize(Array.Empty<Channel>()));
    }

    [Fact]
    public void Deleting_a_channel_leaves_the_remaining_distinct_ranks_stable()
    {
        var alpha = Ranked("Alpha", 0);
        var gamma = Ranked("Gamma", 10);
        var remaining = new[] { alpha, gamma };

        var repaired = ChannelRanking.Normalize(remaining);

        Assert.False(repaired);
        Assert.Equal(new[] { 0, 10 }, remaining.Select(channel => channel.SortOrder));
        Assert.Equal(new[] { "Alpha", "Gamma" }, ChannelOrderingNames(remaining));
    }

    [Fact]
    public void Next_rank_appends_after_the_highest_value_and_starts_at_zero()
    {
        Assert.Equal(0, ChannelRanking.NextRank(Array.Empty<Channel>()));
        Assert.Equal(1, ChannelRanking.NextRank(new[] { Ranked("Only", 0) }));
        Assert.Equal(6, ChannelRanking.NextRank(new[] { Ranked("Alpha", 2), Ranked("Beta", 5) }));
    }

    [Fact]
    public void Reorder_moves_a_channel_down_in_the_full_list()
    {
        var channels = new[] { Ranked("Alpha", 0), Ranked("Bravo", 1), Ranked("Charlie", 2) };
        var visible = channels.Select(channel => channel.Id).ToArray();

        var changed = ChannelRanking.Reorder(
            channels,
            visible,
            channels[0].Id,
            channels[2].Id,
            placeAfter: true);

        Assert.True(changed);
        Assert.Equal(new[] { "Bravo", "Charlie", "Alpha" }, OrderedNames(channels));
        Assert.Equal(new[] { 0, 1, 2 }, channels.OrderBy(c => c.SortOrder).Select(c => c.SortOrder));
    }

    [Fact]
    public void Reorder_in_a_filtered_view_keeps_hidden_channels_in_their_slots()
    {
        var alpha = Ranked("Alpha", 0);
        var bravo = Ranked("Bravo", 1);
        var charlie = Ranked("Charlie", 2);
        var delta = Ranked("Delta", 3);
        var echo = Ranked("Echo", 4);
        var channels = new[] { alpha, bravo, charlie, delta, echo };
        var visible = new[] { alpha.Id, charlie.Id, echo.Id };

        var changed = ChannelRanking.Reorder(channels, visible, echo.Id, alpha.Id, placeAfter: false);

        Assert.True(changed);
        Assert.Equal(
            new[] { "Echo", "Bravo", "Alpha", "Delta", "Charlie" },
            OrderedNames(channels));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, channels.OrderBy(c => c.SortOrder).Select(c => c.SortOrder));
    }

    [Fact]
    public void Reorder_in_a_filtered_view_can_move_a_channel_the_other_way()
    {
        var alpha = Ranked("Alpha", 0);
        var bravo = Ranked("Bravo", 1);
        var charlie = Ranked("Charlie", 2);
        var delta = Ranked("Delta", 3);
        var echo = Ranked("Echo", 4);
        var channels = new[] { alpha, bravo, charlie, delta, echo };
        var visible = new[] { alpha.Id, charlie.Id, echo.Id };

        var changed = ChannelRanking.Reorder(channels, visible, alpha.Id, charlie.Id, placeAfter: true);

        Assert.True(changed);
        Assert.Equal(
            new[] { "Charlie", "Bravo", "Alpha", "Delta", "Echo" },
            OrderedNames(channels));
    }

    [Fact]
    public void A_drop_that_does_not_change_the_visible_order_is_a_no_op()
    {
        var alpha = Ranked("Alpha", 0);
        var bravo = Ranked("Bravo", 1);
        var charlie = Ranked("Charlie", 2);
        var channels = new[] { alpha, bravo, charlie };

        var changed = ChannelRanking.Reorder(
            channels,
            channels.Select(channel => channel.Id).ToArray(),
            alpha.Id,
            bravo.Id,
            placeAfter: false);

        Assert.False(changed);
        Assert.Equal(new[] { 0, 1, 2 }, channels.Select(channel => channel.SortOrder));
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie" }, OrderedNames(channels));
    }

    [Fact]
    public void Reorder_rejects_the_same_channel_an_unknown_channel_or_a_hidden_target()
    {
        var alpha = Ranked("Alpha", 0);
        var bravo = Ranked("Bravo", 1);
        var charlie = Ranked("Charlie", 2);
        var channels = new[] { alpha, bravo, charlie };

        Assert.False(ChannelRanking.Reorder(
            channels, channels.Select(channel => channel.Id).ToArray(), alpha.Id, alpha.Id, placeAfter: true));
        Assert.False(ChannelRanking.Reorder(
            channels, channels.Select(channel => channel.Id).ToArray(), Guid.NewGuid(), alpha.Id, placeAfter: true));
        Assert.False(ChannelRanking.Reorder(
            channels, new[] { alpha.Id, charlie.Id }, alpha.Id, bravo.Id, placeAfter: true));

        Assert.Equal(new[] { 0, 1, 2 }, channels.Select(channel => channel.SortOrder));
    }

    private static string[] OrderedNames(IEnumerable<Channel> channels) =>
        channels
            .OrderBy(channel => channel.SortOrder)
            .Select(channel => channel.DisplayName)
            .ToArray();

    private static string[] ChannelOrderingNames(IEnumerable<Channel> channels) =>
        channels
            .OrderBy(channel => channel.SortOrder)
            .Select(channel => channel.DisplayName)
            .ToArray();
}
