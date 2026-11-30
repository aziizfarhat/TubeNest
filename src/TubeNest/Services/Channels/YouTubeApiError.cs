namespace TubeNest.Services.Channels;

/// <summary>
/// Why a YouTube API call failed. Mapped to a localized message by the UI.
/// Never exposes the request URL, API key, or any credential material.
/// </summary>
public enum YouTubeApiFailure
{
    /// <summary>No API key is configured in secrets.json.</summary>
    NotConfigured,

    /// <summary>The API key is invalid, expired, or malformed.</summary>
    InvalidKey,

    /// <summary>The YouTube Data API is not enabled for this key's project.</summary>
    ApiNotEnabled,

    /// <summary>The daily quota has been exhausted.</summary>
    QuotaExceeded,

    /// <summary>The channel was not found (404).</summary>
    ChannelNotFound,

    /// <summary>The URL format is not a supported YouTube channel address.</summary>
    UnsupportedUrl,

    /// <summary>The request timed out.</summary>
    Timeout,

    /// <summary>A network-level failure (DNS, connection refused, TLS, etc.).</summary>
    NetworkFailure,

    /// <summary>An unexpected HTTP status or malformed response body.</summary>
    UnexpectedResponse,
}

/// <summary>
/// Thrown when a YouTube Data API call cannot complete. The message is always a
/// generic, localized-safe string — never the request URL or the API key.
/// </summary>
public sealed class YouTubeApiException : Exception
{
    public YouTubeApiFailure Failure { get; }

    public YouTubeApiException(YouTubeApiFailure failure, string message)
        : base(message)
    {
        Failure = failure;
    }
}
