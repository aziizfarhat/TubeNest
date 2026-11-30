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

    private static string[] ChannelOrderingNames(IEnumerable<Channel> channels) =>
        channels
            .OrderBy(channel => channel.SortOrder)
            .Select(channel => channel.DisplayName)
            .ToArray();
}
