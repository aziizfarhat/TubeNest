namespace TubeNest.Services.Channels;

/// <summary>
/// Downloads a remote channel avatar into the local cache. Kept behind an interface so the
/// manager and view models can be tested without any network access.
/// </summary>
public interface IAvatarDownloader
{
    /// <summary>
    /// Downloads and caches an avatar over HTTPS. Reuses a previously cached file for the same
    /// URL. Returns a failure result (never throws for expected network/image problems) so the
    /// caller can fall back to the placeholder.
    /// </summary>
    Task<AvatarDownloadResult> DownloadAsync(
        string? remoteUrl,
        CancellationToken cancellationToken = default);
}
