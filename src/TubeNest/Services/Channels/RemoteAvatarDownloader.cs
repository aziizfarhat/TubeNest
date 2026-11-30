using System.Security.Cryptography;
using System.Text;

namespace TubeNest.Services.Channels;

/// <summary>
/// Downloads remote avatars over HTTPS, validates the image magic bytes, enforces a size limit
/// and stores the file in <see cref="AvatarCache"/> under a name derived from the URL. The same
/// URL always maps to the same file, so a repeated refresh reuses the cached image instead of
/// downloading it again, and the avatar stays available offline.
/// </summary>
public sealed class RemoteAvatarDownloader : IAvatarDownloader
{
    private const int ChunkSize = 81920;

    private readonly AvatarCache _cache;
    private readonly Func<HttpClient> _clientFactory;
    private readonly TimeSpan _timeout;

    public RemoteAvatarDownloader(
        AvatarCache cache,
        Func<HttpClient> clientFactory,
        TimeSpan? timeout = null)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _clientFactory = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
        _timeout = timeout ?? AvatarCache.DownloadTimeout;
    }

    /// <inheritdoc/>
    public async Task<AvatarDownloadResult> DownloadAsync(
        string? remoteUrl,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(remoteUrl, UriKind.Absolute, out var uri))
        {
            return AvatarDownloadResult.Fail(AvatarDownloadError.InvalidUrl);
        }

        // Avatars are only ever fetched over HTTPS; a plain-http URL is refused rather than
        // silently upgraded, so a hand-edited metadata file cannot downgrade the transport.
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return AvatarDownloadResult.Fail(AvatarDownloadError.NotHttps);
        }

        var stem = "remote-" + Hash(uri.AbsoluteUri);
        var cached = _cache.FindByStem(stem);
        if (cached is not null)
        {
            return AvatarDownloadResult.Success(cached);
        }

        var client = _clientFactory();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(_timeout);

        byte[] content;
        try
        {
            using var response = await client
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, linked.Token)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return AvatarDownloadResult.Fail(AvatarDownloadError.DownloadFailed);
            }

            if (response.Content.Headers.ContentLength is > AvatarCache.MaxBytes)
            {
                return AvatarDownloadResult.Fail(AvatarDownloadError.TooLarge);
            }

            await using var stream = await response.Content
                .ReadAsStreamAsync(linked.Token)
                .ConfigureAwait(false);

            using var buffer = new MemoryStream();
            var chunk = new byte[ChunkSize];
            int read;
            while ((read = await stream.ReadAsync(chunk, linked.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > AvatarCache.MaxBytes)
                {
                    return AvatarDownloadResult.Fail(AvatarDownloadError.TooLarge);
                }

                buffer.Write(chunk, 0, read);
            }

            content = buffer.ToArray();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && linked.IsCancellationRequested)
        {
            return AvatarDownloadResult.Fail(AvatarDownloadError.Timeout);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or NotSupportedException)
        {
            return AvatarDownloadResult.Fail(AvatarDownloadError.DownloadFailed);
        }

        var extension = AvatarCache.DetectExtension(content);
        if (extension is null)
        {
            return AvatarDownloadResult.Fail(AvatarDownloadError.NotAnImage);
        }

        var relative = _cache.WriteRemote(stem + extension, content);
        return relative is null
            ? AvatarDownloadResult.Fail(AvatarDownloadError.DownloadFailed)
            : AvatarDownloadResult.Success(relative);
    }

    /// <summary>Stable, filename-safe hash of the URL, so the cache key is deterministic.</summary>
    private static string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes.AsSpan(0, 8)).ToLowerInvariant();
    }
}
