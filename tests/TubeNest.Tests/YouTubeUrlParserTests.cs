using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class YouTubeUrlParserTests
{
    private const string ValidChannelId = "UCabcdefghijklmnopqrstuv";

    [Fact]
    public void A_handle_url_is_accepted_and_canonicalized()
    {
        var result = YouTubeUrlParser.Parse("https://www.youtube.com/@Deep.Field-1_2");

        Assert.True(result.IsSuccess);
        Assert.Equal(YouTubeUrlError.None, result.Error);
        Assert.Equal(YouTubeReferenceKind.Handle, result.Channel!.Kind);
        Assert.Equal("@Deep.Field-1_2", result.Channel.Handle);
        Assert.Null(result.Channel.ChannelId);
        Assert.Equal("https://www.youtube.com/@Deep.Field-1_2", result.Channel.CanonicalUrl);
        Assert.Equal("https://www.youtube.com/@deep.field-1_2", result.Channel.NormalizedUrl);
    }

    [Theory]
    [InlineData("youtube.com/@deepfield")]
    [InlineData("www.youtube.com/@deepfield")]
    [InlineData("m.youtube.com/@deepfield")]
    [InlineData("music.youtube.com/@deepfield")]
    [InlineData("http://www.youtube.com/@deepfield")]
    public void A_missing_scheme_or_a_mobile_host_is_accepted(string input)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://www.youtube.com/@deepfield", result.Channel!.CanonicalUrl);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@deepfield?si=tracking#top")]
    [InlineData("https://www.youtube.com/@deepfield/?si=tracking")]
    [InlineData("  https://www.youtube.com/@deepfield  ")]
    public void Queries_fragments_and_outer_whitespace_are_stripped(string input)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://www.youtube.com/@deepfield", result.Channel!.CanonicalUrl);
    }

    [Theory]
    [InlineData("videos")]
    [InlineData("about")]
    [InlineData("playlists")]
    [InlineData("community")]
    public void A_known_channel_tab_is_tolerated(string tab)
    {
        var result = YouTubeUrlParser.Parse($"https://www.youtube.com/@deepfield/{tab}");

        Assert.True(result.IsSuccess);
        Assert.Equal("https://www.youtube.com/@deepfield", result.Channel!.CanonicalUrl);
    }

    [Fact]
    public void A_channel_id_url_is_accepted()
    {
        var result = YouTubeUrlParser.Parse($"https://www.youtube.com/channel/{ValidChannelId}");

        Assert.True(result.IsSuccess);
        Assert.Equal(YouTubeReferenceKind.ChannelId, result.Channel!.Kind);
        Assert.Equal(ValidChannelId, result.Channel.ChannelId);
        Assert.Null(result.Channel.Handle);
        Assert.Equal($"https://www.youtube.com/channel/{ValidChannelId}", result.Channel.CanonicalUrl);
        Assert.Equal(ValidChannelId, result.Channel.Identity);
    }

    [Fact]
    public void A_channel_id_tab_keeps_the_channel_identity()
    {
        var result = YouTubeUrlParser.Parse($"https://www.youtube.com/channel/{ValidChannelId}/videos");

        Assert.True(result.IsSuccess);
        Assert.Equal(ValidChannelId, result.Channel!.ChannelId);
    }

    [Fact]
    public void Channel_id_case_is_preserved_for_duplicate_detection()
    {
        var mixedCase = "UCAbCdEfGhIjKlMnOpQrStUv";
        Assert.Equal(24, mixedCase.Length);

        var result = YouTubeUrlParser.Parse($"https://www.youtube.com/channel/{mixedCase}");

        Assert.True(result.IsSuccess);
        Assert.Equal(mixedCase, result.Channel!.ChannelId);
        Assert.Equal(mixedCase, result.Channel.Identity);
    }

    [Theory]
    [InlineData("https://www.youtube.com/user/SomeOne", YouTubeReferenceKind.User, "https://www.youtube.com/user/SomeOne")]
    [InlineData("https://www.youtube.com/c/Some-One", YouTubeReferenceKind.CustomName, "https://www.youtube.com/c/Some-One")]
    public void Legacy_channel_addresses_are_accepted(
        string input,
        YouTubeReferenceKind kind,
        string canonical)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.True(result.IsSuccess);
        Assert.Equal(kind, result.Channel!.Kind);
        Assert.Equal(canonical, result.Channel.CanonicalUrl);
    }

    [Theory]
    [InlineData("", YouTubeUrlError.Empty)]
    [InlineData("   ", YouTubeUrlError.Empty)]
    [InlineData("@handle", YouTubeUrlError.NotYouTube)]
    [InlineData("https://example.com/@handle", YouTubeUrlError.NotYouTube)]
    [InlineData("https://www.youtube.com.evil.example/@handle", YouTubeUrlError.NotYouTube)]
    [InlineData("https://www.youtube.com@evil.example/@handle", YouTubeUrlError.Malformed)]
    [InlineData("https://youtu.be/abcdefghijk", YouTubeUrlError.ShortLink)]
    [InlineData("https://www.youtube.com/watch?v=abcdefghijk", YouTubeUrlError.Video)]
    [InlineData("https://www.youtube.com/shorts/abcdefghijk", YouTubeUrlError.Video)]
    [InlineData("https://www.youtube.com/live/abcdefghijk", YouTubeUrlError.Video)]
    [InlineData("https://www.youtube.com/embed/abcdefghijk", YouTubeUrlError.Video)]
    [InlineData("https://www.youtube.com/v/abcdefghijk", YouTubeUrlError.Video)]
    [InlineData("https://www.youtube.com/playlist?list=PL123", YouTubeUrlError.Playlist)]
    [InlineData("https://www.youtube.com/results?search_query=x", YouTubeUrlError.Unsupported)]
    [InlineData("https://www.youtube.com/", YouTubeUrlError.Unsupported)]
    [InlineData("https://www.youtube.com/@", YouTubeUrlError.InvalidHandle)]
    [InlineData("https://www.youtube.com/@bad handle", YouTubeUrlError.InvalidHandle)]
    [InlineData("https://www.youtube.com/@x/watch", YouTubeUrlError.Unsupported)]
    [InlineData("https://www.youtube.com/@x/videos/extra", YouTubeUrlError.Unsupported)]
    [InlineData("https://www.youtube.com/channel/UC123", YouTubeUrlError.InvalidChannelId)]
    [InlineData("https://www.youtube.com/channel/", YouTubeUrlError.InvalidChannelId)]
    [InlineData("https://www.youtube.com/user/", YouTubeUrlError.InvalidUserName)]
    [InlineData("https://www.youtube.com/c/bad!name", YouTubeUrlError.InvalidUserName)]
    [InlineData("javascript:alert(1)", YouTubeUrlError.UnsupportedScheme)]
    [InlineData("file:///C:/Windows/system32/calc.exe", YouTubeUrlError.UnsupportedScheme)]
    [InlineData("ftp://www.youtube.com/@handle", YouTubeUrlError.UnsupportedScheme)]
    [InlineData("https://www.youtube.com:8080/@handle", YouTubeUrlError.Malformed)]
    [InlineData("https://user:password@www.youtube.com/@handle", YouTubeUrlError.Malformed)]
    public void Unsupported_or_malicious_input_is_refused_with_a_reason(
        string input,
        YouTubeUrlError expected)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error);
        Assert.Null(result.Channel);
    }

    [Fact]
    public void Handle_normalization_adds_the_at_sign_and_checks_the_characters()
    {
        Assert.Equal("@deep.field", YouTubeUrlParser.NormalizeHandle("  deep.field "));
        Assert.Equal("@deep_field", YouTubeUrlParser.NormalizeHandle("@deep_field"));
        Assert.Null(YouTubeUrlParser.NormalizeHandle(""));
        Assert.Null(YouTubeUrlParser.NormalizeHandle("bad name"));
        Assert.Null(YouTubeUrlParser.NormalizeHandle("bad/name"));
        Assert.True(YouTubeUrlParser.IsValidHandle("@abc"));
        Assert.False(YouTubeUrlParser.IsValidHandle("@"));
    }

    [Theory]
    [InlineData("https://www.youtube.com/@AstroF%C3%A9cond", "@AstroFécond")]
    [InlineData("https://www.youtube.com/@AstroFécond", "@AstroFécond")]
    [InlineData("https://www.youtube.com/@AstroFe\u0301cond", "@AstroFécond")]
    [InlineData("https://www.youtube.com/@%D9%82%D8%B1%D9%8A%D8%A9%D8%A7%D9%84%D8%AC%D8%AF%D8%A9", "@قريةالجدة")]
    [InlineData("https://www.youtube.com/@قريةالجدة", "@قريةالجدة")]
    public void Unicode_handles_are_accepted_raw_or_percent_encoded(string input, string expectedHandle)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.True(result.IsSuccess, result.Error.ToString());
        Assert.Equal(YouTubeReferenceKind.Handle, result.Channel!.Kind);
        Assert.Equal(expectedHandle, result.Channel.Handle);
        Assert.Equal("https://www.youtube.com/" + expectedHandle, result.Channel.CanonicalUrl);
        Assert.Equal(
            "https://www.youtube.com/" + expectedHandle.ToLowerInvariant(),
            result.Channel.NormalizedUrl);
    }

    [Theory]
    [InlineData("https://www.youtube.com/gabby16bit", "gabby16bit", "https://www.youtube.com/gabby16bit")]
    [InlineData("https://www.youtube.com/gabby16bit/videos?si=tracking", "gabby16bit", "https://www.youtube.com/gabby16bit")]
    [InlineData("https://www.youtube.com/%67abby16bit", "gabby16bit", "https://www.youtube.com/gabby16bit")]
    [InlineData("https://www.youtube.com/c/LamaFaché", "LamaFaché", "https://www.youtube.com/c/LamaFaché")]
    [InlineData("https://www.youtube.com/c/LamaFach%C3%A9", "LamaFaché", "https://www.youtube.com/c/LamaFaché")]
    [InlineData("https://www.youtube.com/c/LamaFache\u0301", "LamaFaché", "https://www.youtube.com/c/LamaFaché")]
    public void Legacy_single_segment_and_c_names_are_accepted(
        string input,
        string expectedName,
        string expectedCanonical)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.True(result.IsSuccess, result.Error.ToString());
        Assert.Equal(YouTubeReferenceKind.CustomName, result.Channel!.Kind);
        Assert.Equal(expectedName, result.Channel.RequestName);
        Assert.Equal(expectedCanonical, result.Channel.CanonicalUrl);
        Assert.Equal(expectedCanonical.ToLowerInvariant(), result.Channel.NormalizedUrl);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@AstroF%C3%A9cond")]
    [InlineData("https://www.youtube.com/@AstroFécond")]
    [InlineData("https://www.youtube.com/@AstroFe\u0301cond")]
    public void Encoded_raw_and_decomposed_handles_share_one_identity(string input)
    {
        var parsed = YouTubeUrlParser.Parse(input).Channel!;

        Assert.Equal("https://www.youtube.com/@astrofécond", parsed.Identity);
    }

    [Theory]
    [InlineData("https://www.youtube.com/c/LamaFach%C3%A9")]
    [InlineData("https://www.youtube.com/c/LamaFaché")]
    [InlineData("https://www.youtube.com/c/LamaFache\u0301")]
    public void Encoded_raw_and_decomposed_custom_names_share_one_identity(string input)
    {
        var parsed = YouTubeUrlParser.Parse(input).Channel!;

        Assert.Equal("https://www.youtube.com/c/lamafaché", parsed.Identity);
    }

    [Theory]
    [InlineData("https://www.youtube.com/feed/trending")]
    [InlineData("https://www.youtube.com/results")]
    [InlineData("https://www.youtube.com/hashtag/travel")]
    [InlineData("https://www.youtube.com/premium")]
    [InlineData("https://www.youtube.com/account")]
    [InlineData("https://www.youtube.com/gaming")]
    [InlineData("https://www.youtube.com/music")]
    [InlineData("https://www.youtube.com/about")]
    [InlineData("https://www.youtube.com/videos")]
    [InlineData("https://www.youtube.com/%77atch")]
    public void A_reserved_single_segment_is_never_treated_as_a_custom_name(string input)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@bad%20handle")]
    [InlineData("https://www.youtube.com/@bad%2Fhandle")]
    [InlineData("https://www.youtube.com/@name%2Bplus")]
    public void A_decoded_name_with_illegal_characters_is_refused(string input)
    {
        var result = YouTubeUrlParser.Parse(input);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Handle_normalization_decodes_and_composes_unicode()
    {
        Assert.Equal("@AstroFécond", YouTubeUrlParser.NormalizeHandle("AstroF%C3%A9cond"));
        Assert.Equal("@AstroFécond", YouTubeUrlParser.NormalizeHandle("AstroFe\u0301cond"));
        Assert.Equal("@قريةالجدة", YouTubeUrlParser.NormalizeHandle("@قريةالجدة"));
    }

    [Fact]
    public void The_identity_prefers_the_channel_id_over_the_normalized_url()
    {
        var channel = YouTubeUrlParser.Parse($"https://www.youtube.com/channel/{ValidChannelId}").Channel!;
        var handle = YouTubeUrlParser.Parse("https://www.youtube.com/@DeepField").Channel!;

        Assert.Equal(ValidChannelId, channel.Identity);
        Assert.Equal("https://www.youtube.com/@deepfield", handle.Identity);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@handle", true)]
    [InlineData("http://youtube.com/channel/UCabcdefghijklmnopqrstuv", true)]
    [InlineData("https://m.youtube.com/@handle", true)]
    [InlineData("https://youtu.be/abcdefghijk", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///C:/Windows/system32/calc.exe", false)]
    [InlineData("https://example.com/@handle", false)]
    [InlineData("https://www.youtube.com.evil.example/@handle", false)]
    [InlineData("https://www.youtube.com:8080/@handle", false)]
    [InlineData("https://user:password@www.youtube.com/@handle", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_http_youtube_urls_are_ever_launched(string? url, bool expected)
    {
        var accepted = YouTubeUrlParser.TryCreateLaunchUri(url, out var uri);

        Assert.Equal(expected, accepted);
        if (expected)
        {
            Assert.NotNull(uri);
            Assert.True(uri!.Scheme is "http" or "https");
        }
        else
        {
            Assert.Null(uri);
        }
    }
}
