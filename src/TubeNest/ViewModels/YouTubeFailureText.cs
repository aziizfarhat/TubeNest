using TubeNest.Services.Channels;

namespace TubeNest.ViewModels;

/// <summary>
/// Maps a <see cref="YouTubeApiFailure"/> to the localization key shown to the user. Shared by
/// the editor lookup and the refresh command so both always describe a failure the same way.
/// The key never contains the request URL or the API key.
/// </summary>
internal static class YouTubeFailureText
{
    public static string Key(YouTubeApiFailure failure) => failure switch
    {
        YouTubeApiFailure.NotConfigured => "Channel.Error.Metadata.NotConfigured",
        YouTubeApiFailure.InvalidKey => "Channel.Error.Metadata.InvalidKey",
        YouTubeApiFailure.ApiNotEnabled => "Channel.Error.Metadata.NotEnabled",
        YouTubeApiFailure.QuotaExceeded => "Channel.Error.Metadata.Quota",
        YouTubeApiFailure.ChannelNotFound => "Channel.Error.Metadata.NotFound",
        YouTubeApiFailure.UnsupportedUrl => "Channel.Lookup.UnsupportedUrl",
        YouTubeApiFailure.Timeout => "Channel.Error.Metadata.Timeout",
        YouTubeApiFailure.NetworkFailure => "Channel.Error.Metadata.Network",
        _ => "Channel.Error.Metadata.Unexpected",
    };
}
