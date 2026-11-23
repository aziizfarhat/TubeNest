#if DEBUG
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

/// <summary>
/// Guards the development-only sample data. These tests only exist in Debug builds,
/// which is also the only configuration where <see cref="DevSeedData"/> is compiled.
/// </summary>
public class DevSeedDataTests
{
    [Fact]
    public void Provides_sixteen_sample_channels()
    {
        Assert.Equal(16, DevSeedData.CreateChannels().Count);
    }

    [Fact]
    public void Display_names_are_unique()
    {
        var names = DevSeedData.CreateChannels().Select(channel => channel.DisplayName).ToArray();

        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Every_category_reference_exists_in_the_built_in_catalog()
    {
        var known = BuiltInCategories.Create()
            .Select(category => category.Id)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var channel in DevSeedData.CreateChannels().Where(channel => channel.CategoryId is not null))
        {
            Assert.Contains(channel.CategoryId!, known);
        }
    }

    [Fact]
    public void Every_sample_channel_has_a_youtube_url()
    {
        Assert.All(DevSeedData.CreateChannels(), channel =>
        {
            Assert.StartsWith("https://www.youtube.com/", channel.Url, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(channel.Handle));
            Assert.False(string.IsNullOrWhiteSpace(channel.Description));
        });
    }

    [Fact]
    public void Sample_covers_favorites_and_the_uncategorized_filter()
    {
        var channels = DevSeedData.CreateChannels();

        Assert.Contains(channels, channel => channel.IsFavorite);
        Assert.Contains(channels, channel => channel.CategoryId is null);
    }

    [Fact]
    public void Every_call_returns_fresh_instances()
    {
        var first = DevSeedData.CreateChannels();
        var second = DevSeedData.CreateChannels();

        Assert.Empty(first.Select(channel => channel.Id).Intersect(second.Select(channel => channel.Id)));
    }
}
#endif
