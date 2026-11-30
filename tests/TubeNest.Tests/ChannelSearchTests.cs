using TubeNest.Models;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelSearchTests
{
    private static Channel Channel(
        string name = "Deep Field",
        string? handle = "@deepfield",
        string? description = null,
        string? notes = null) => new()
    {
        Name = name,
        Handle = handle,
        Url = "https://www.youtube.com/@channel",
        Description = description,
        CustomNotes = notes,
    };

    [Theory]
    [InlineData("ÉCLAIR", "eclair")]
    [InlineData("  Cœur   ouvert ", "coeur ouvert")]
    [InlineData("Straße", "strasse")]
    [InlineData("Aeræ", "aerae")]
    public void Normalization_is_case_and_accent_insensitive(string input, string expected)
    {
        Assert.Equal(expected, ChannelSearch.Normalize(input));
    }

    [Theory]
    [InlineData("deep")]
    [InlineData("FIELD")]
    [InlineData("deep field")]
    [InlineData("field deep")]
    public void Search_matches_the_name_in_any_case_or_word_order(string query)
    {
        Assert.True(ChannelSearch.Matches(Channel(), query));
    }

    [Fact]
    public void Search_matches_the_handle_description_and_notes()
    {
        var channel = Channel(description: "Lentilles et télescopes", notes: "À revoir en janvier");

        Assert.True(ChannelSearch.Matches(channel, "@deep"));
        Assert.True(ChannelSearch.Matches(channel, "telescopes"));
        Assert.True(ChannelSearch.Matches(channel, "JANVIER"));
    }

    [Fact]
    public void Search_uses_the_api_description_and_handle_as_a_fallback()
    {
        var channel = Channel(handle: null);
        channel.Metadata = new ChannelMetadata
        {
            Handle = "@api-handle",
            Description = "Astronomie profonde",
        };

        Assert.True(ChannelSearch.Matches(channel, "api-handle"));
        Assert.True(ChannelSearch.Matches(channel, "astronomie"));
    }

    [Fact]
    public void Several_words_must_all_be_present()
    {
        var channel = Channel(description: "Space telescope");

        Assert.True(ChannelSearch.Matches(channel, "space telescope"));
        Assert.False(ChannelSearch.Matches(channel, "space kitchen"));
    }

    [Fact]
    public void An_empty_query_matches_everything_and_unrelated_text_matches_nothing()
    {
        Assert.True(ChannelSearch.Matches(Channel(), ""));
        Assert.True(ChannelSearch.Matches(Channel(), "   "));
        Assert.False(ChannelSearch.Matches(Channel(), "quantum"));
    }
}
