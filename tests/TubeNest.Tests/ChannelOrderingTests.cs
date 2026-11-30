using TubeNest.Models;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelOrderingTests
{
    private static Channel Channel(
        string name,
        int rank = 0,
        string? handle = "@handle",
        string? categoryId = null,
        DateTimeOffset? dateAdded = null)
    {
        var channel = TestData.CreateChannel(
            name,
            categoryId: categoryId,
            sortOrder: rank,
            handle: handle,
            dateAdded: dateAdded);

        if (handle is null)
        {
            channel.Handle = null;
        }

        return channel;
    }

    private static string[] Names(IEnumerable<Channel> channels) =>
        channels.Select(channel => channel.DisplayName).ToArray();

    [Fact]
    public void Personalized_uses_the_custom_rank_and_then_the_id()
    {
        var first = Channel("Alpha", rank: 5);
        first.Id = new Guid("00000000-0000-0000-0000-000000000001");
        var second = Channel("Beta", rank: 1);
        var third = Channel("Gamma", rank: 5);
        third.Id = new Guid("00000000-0000-0000-0000-000000000002");

        var ordered = ChannelOrdering.SortPersonalized(new[] { first, second, third });

        Assert.Equal(new[] { "Beta", "Alpha", "Gamma" }, Names(ordered));
    }

    [Fact]
    public void Name_sorts_ignore_case_and_accents_in_both_directions()
    {
        var channels = new[]
        {
            Channel("Zebra"),
            Channel("éclair"),
            Channel("Alpha"),
        };

        Assert.Equal(
            new[] { "Alpha", "éclair", "Zebra" },
            Names(ChannelOrdering.SortByName(channels, descending: false)));
        Assert.Equal(
            new[] { "Zebra", "éclair", "Alpha" },
            Names(ChannelOrdering.SortByName(channels, descending: true)));
    }

    [Fact]
    public void Handle_sorts_put_missing_handles_last_in_both_directions()
    {
        var channels = new[]
        {
            Channel("Zulu", handle: "@Zulu"),
            Channel("Alpha", handle: "@alpha"),
            Channel("Bravo", handle: null),
            Channel("Charlie", handle: "   "),
        };

        Assert.Equal(
            new[] { "Alpha", "Zulu", "Bravo", "Charlie" },
            Names(ChannelOrdering.SortByHandle(channels, descending: false)));
        Assert.Equal(
            new[] { "Zulu", "Alpha", "Bravo", "Charlie" },
            Names(ChannelOrdering.SortByHandle(channels, descending: true)));
    }

    [Fact]
    public void Handle_sorts_fall_back_to_the_api_handle()
    {
        var channel = Channel("No handle", handle: null);
        channel.Metadata = new ChannelMetadata { Handle = "@api-handle" };
        var other = Channel("Beta", handle: "@beta");

        Assert.Equal(
            new[] { "No handle", "Beta" },
            Names(ChannelOrdering.SortByHandle(new[] { other, channel }, descending: false)));
    }

    [Fact]
    public void Date_sorts_use_the_added_date_with_newest_first_available()
    {
        var old = Channel("Old", dateAdded: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var recent = Channel("Recent", dateAdded: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var middle = Channel("Middle", dateAdded: new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(
            new[] { "Recent", "Middle", "Old" },
            Names(ChannelOrdering.SortByDate(new[] { old, recent, middle }, newestFirst: true)));
        Assert.Equal(
            new[] { "Old", "Middle", "Recent" },
            Names(ChannelOrdering.SortByDate(new[] { old, recent, middle }, newestFirst: false)));
    }

    [Fact]
    public void Equal_primary_keys_fall_back_to_the_custom_rank_and_then_the_id()
    {
        var first = Channel("Same", rank: 3);
        first.Id = new Guid("00000000-0000-0000-0000-000000000001");
        var second = Channel("Same", rank: 3);
        second.Id = new Guid("00000000-0000-0000-0000-000000000002");
        var earlierRank = Channel("Same", rank: 0);
        earlierRank.Id = new Guid("00000000-0000-0000-0000-000000000003");

        var ascending = ChannelOrdering.SortByName(new[] { second, first, earlierRank }, descending: false);
        var descending = ChannelOrdering.SortByName(new[] { second, first, earlierRank }, descending: true);

        // Ties are stable in both directions: rank, then id, never the reversed direction.
        Assert.Equal(new[] { earlierRank.Id, first.Id, second.Id }, ascending.Select(c => c.Id));
        Assert.Equal(new[] { earlierRank.Id, first.Id, second.Id }, descending.Select(c => c.Id));
    }

    [Fact]
    public void Every_sort_is_a_projection_and_never_rewrites_the_custom_rank()
    {
        var channels = new[]
        {
            Channel("Beta", rank: 2),
            Channel("Alpha", rank: 0),
            Channel("Gamma", rank: 1),
        };
        var ranks = channels.Select(channel => channel.SortOrder).ToArray();

        foreach (var option in Enum.GetValues<ChannelSortOption>())
        {
            ChannelOrdering.Sort(channels, option);
        }

        Assert.Equal(ranks, channels.Select(channel => channel.SortOrder));
        Assert.Equal(
            new[] { "Alpha", "Gamma", "Beta" },
            Names(ChannelOrdering.Sort(channels, ChannelSortOption.Personalized)));
    }

    [Fact]
    public void The_category_sort_orders_a_flat_set_by_name()
    {
        var channels = new[]
        {
            Channel("Beta", categoryId: "science"),
            Channel("Alpha", categoryId: "gaming"),
            Channel("Charlie", categoryId: null),
        };

        Assert.Equal(
            new[] { "Alpha", "Beta", "Charlie" },
            Names(ChannelOrdering.Sort(channels, ChannelSortOption.Category)));
    }

    [Fact]
    public void Sorting_an_empty_set_returns_an_empty_set()
    {
        foreach (var option in Enum.GetValues<ChannelSortOption>())
        {
            Assert.Empty(ChannelOrdering.Sort(Array.Empty<Channel>(), option));
        }
    }
}
