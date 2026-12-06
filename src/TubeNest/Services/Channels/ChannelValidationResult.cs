namespace TubeNest.Services.Channels;

/// <summary>Reason a channel draft was rejected. Mapped to a localized message by the UI.</summary>
public enum ChannelValidationError
{
    None,
    NameRequired,
    NameTooLong,
    UrlRequired,
    UrlNotYouTube,
    UrlUnsupportedScheme,
    UrlMalformed,
    UrlShortLink,
    UrlVideo,
    UrlPlaylist,
    UrlUnsupported,
    UrlInvalidHandle,
    UrlInvalidChannelId,
    UrlInvalidUserName,
    Duplicate,
    CategoryNotFound,
    InvalidHandle,
    AvatarMissing,
    AvatarNotAnImage,
    AvatarTooLarge,
    AvatarCopyFailed,
    SampleLocked,
    NotFound,

    /// <summary>The YouTube lookup failed; see <see cref="ChannelSaveResult.YouTubeFailure"/>.</summary>
    MetadataFailed,

    /// <summary>The change was kept in memory but could not be written to disk.</summary>
    SaveFailed,
}

/// <summary>Outcome of a channel create/update/delete/toggle operation.</summary>
/// <param name="IsPartial">
/// The operation succeeded, but some API metadata could not be retrieved or stored. A metadata
/// refresh uses this to report a warning instead of a full success.
/// </param>
public readonly record struct ChannelSaveResult(
    bool IsSuccess,
    Models.Channel? Channel,
    ChannelValidationError Error,
    string? ExistingChannelName = null,
    YouTubeApiFailure? YouTubeFailure = null,
    bool IsPartial = false)
{
    public static ChannelSaveResult Success(Models.Channel channel) =>
        new(true, channel, ChannelValidationError.None);

    /// <summary>The operation changed the channel, but only part of the metadata was available.</summary>
    public static ChannelSaveResult Partial(Models.Channel channel) =>
        new(true, channel, ChannelValidationError.None, IsPartial: true);

    public static ChannelSaveResult Fail(
        ChannelValidationError error,
        string? existingChannelName = null) =>
        new(false, null, error, existingChannelName);

    public static ChannelSaveResult FailMetadata(YouTubeApiFailure failure) =>
        new(false, null, ChannelValidationError.MetadataFailed, YouTubeFailure: failure);
}
