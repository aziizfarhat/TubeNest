using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>
/// Resolves YouTube channel URLs to metadata via the YouTube Data API v3, and verifies
/// that a stored API key is valid. Kept behind an interface so callers and tests never
/// touch <see cref="HttpClient"/> directly.
/// </summary>
public interface IYouTubeService
{
    /// <summary>True when a non-blank API key is stored in secrets.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Resolves a channel URL to its live metadata. Throws <see cref="YouTubeApiException"/>
    /// on any failure; the exception's <see cref="YouTubeApiException.Failure"/> reason is
    /// safe to show to the user and never contains the URL or the key.
    /// </summary>
    Task<ChannelMetadata> ResolveChannelAsync(
        string channelUrl,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies that an API key is accepted by YouTube. Uses the supplied key (which may be
    /// blank to test the stored one). Returns true when the key is accepted; false or throws
    /// <see cref="YouTubeApiException"/> with the specific failure reason otherwise.
    /// </summary>
    Task<bool> TestConnectionAsync(
        string? apiKey = null,
        CancellationToken cancellationToken = default);
}
