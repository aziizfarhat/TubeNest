using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Channels;

/// <summary>
/// Implementation of <see cref="IYouTubeService"/> over the YouTube Data API v3 REST endpoint.
/// Every request carries the key in the <c>x-goog-api-key</c> header (never in the URL query),
/// and every thrown exception carries a generic, user-safe message that never repeats the
/// request URL or the key.
/// </summary>
/// <remarks>
/// The <see cref="HttpClient"/> is supplied by a factory so tests can inject a delegating
/// handler that returns canned responses. No instance ever touches the real network in tests.
/// </remarks>
public sealed class YouTubeService : IYouTubeService
{
    /// <summary>Well-known channel ID used only for the cheap connectivity test.</summary>
    private const string ConnectivityTestChannelId = "UC_x5XG1OV2P6uZZ5FSM9Ttw";

    private static readonly Uri ApiBase = new("https://www.googleapis.com/youtube/v3/");

    /// <summary>Base address of the YouTube Data API v3 endpoint, exposed for tests.</summary>
    public static Uri ApiBaseUri => ApiBase;

    private readonly Func<HttpClient> _clientFactory;
    private readonly ISecretsStore _secrets;
    private readonly TimeSpan _timeout;

    /// <summary>Creates the service. <paramref name="clientFactory"/> supplies a fresh (or pooled) <see cref="HttpClient"/> per call.</summary>
    public YouTubeService(Func<HttpClient> clientFactory, ISecretsStore secrets, TimeSpan? timeout = null)
    {
        _clientFactory = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        _timeout = timeout ?? TimeSpan.FromSeconds(15);
    }

    /// <inheritdoc/>
    public bool IsConfigured
    {
        get
        {
            var key = _secrets.Load().YoutubeApiKey;
            return !string.IsNullOrWhiteSpace(key);
        }
    }

    /// <inheritdoc/>
    public async Task<ChannelMetadata> ResolveChannelAsync(
        string channelUrl,
        CancellationToken cancellationToken = default)
    {
        var key = _secrets.Load().YoutubeApiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new YouTubeApiException(
                YouTubeApiFailure.NotConfigured,
                "YouTube API is not configured. Add an API key in Settings.");
        }

        var parsed = YouTubeUrlParser.Parse(channelUrl);
        if (!parsed.IsSuccess)
        {
            throw new YouTubeApiException(
                YouTubeApiFailure.UnsupportedUrl,
                "This URL is not a supported YouTube channel address.");
        }

        var reference = parsed.Channel!;
        var queries = YouTubeResolutionStrategy.BuildQueries(reference);
        if (queries.Count == 0)
        {
            throw new YouTubeApiException(
                YouTubeApiFailure.UnsupportedUrl,
                "This URL cannot be resolved through the YouTube API.");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(_timeout);

        var requestedName = reference.RequestName;

        foreach (var query in queries)
        {
            if (query.ForHandle is not null && requestedName is not null)
            {
                var metadata = await TryQueryAsync(query, key, linked.Token, cancellationToken)
                    .ConfigureAwait(false);
                if (metadata is not null && MatchesRequestedName(metadata, requestedName))
                {
                    return metadata;
                }

                // A handle with diacritics may be stored without them. Retry once with the marks
                // removed, but still verify the answer against the original name; an unrelated
                // channel must never be added silently.
                var stripped = StripDiacritics(requestedName);
                if (!string.Equals(stripped, requestedName, StringComparison.Ordinal))
                {
                    var retry = new YouTubeChannelQuery(null, stripped, null, null);
                    var retried = await TryQueryAsync(retry, key, linked.Token, cancellationToken)
                        .ConfigureAwait(false);
                    if (retried is not null && MatchesRequestedName(retried, requestedName))
                    {
                        return retried;
                    }
                }

                continue;
            }

            var resolved = await TryQueryAsync(query, key, linked.Token, cancellationToken)
                .ConfigureAwait(false);
            if (resolved is null)
            {
                continue;
            }

            // search.list is broad; only accept a hit whose custom URL or handle matches the
            // requested name. Otherwise a common name could resolve to a different channel.
            if (query.UsesSearch &&
                requestedName is not null &&
                !MatchesRequestedName(resolved, requestedName))
            {
                continue;
            }

            return resolved;
        }

        throw new YouTubeApiException(
            YouTubeApiFailure.ChannelNotFound,
            "No matching channel was found on YouTube.");
    }

    /// <summary>
    /// Runs one lookup. Returns <c>null</c> when the API answered successfully but no channel
    /// matched, so the caller can try the next (possibly costlier) strategy. Real failures such
    /// as quota, invalid key, timeout and network errors propagate immediately.
    /// </summary>
    private async Task<ChannelMetadata?> TryQueryAsync(
        YouTubeChannelQuery query,
        string key,
        CancellationToken timeoutToken,
        CancellationToken cancellationToken)
    {
        var client = _clientFactory();
        var json = await SendAsync(client, BuildRequestUri(query), key, timeoutToken, cancellationToken)
            .ConfigureAwait(false);

        if (query.UsesSearch)
        {
            // search.list returns channel IDs; resolve the ID with a second, cheap channels.list call.
            var searchOutcome = YouTubeResponseParser.ParseSearchChannelId(json, out var channelId);
            if (searchOutcome == YouTubeParseOutcome.Malformed)
            {
                AppLog.ApiFailed("youtube", "unexpected response");
                throw new YouTubeApiException(
                    YouTubeApiFailure.UnexpectedResponse,
                    "The YouTube API returned an unexpected response.");
            }

            if (channelId is null)
            {
                return null;
            }

            var byId = new YouTubeChannelQuery(channelId, null, null, null);
            json = await SendAsync(
                _clientFactory(),
                BuildRequestUri(byId),
                key,
                timeoutToken,
                cancellationToken).ConfigureAwait(false);
        }

        var outcome = YouTubeResponseParser.ParseChannel(json, out var metadata);
        if (outcome == YouTubeParseOutcome.Malformed)
        {
            AppLog.ApiFailed("youtube", "unexpected response");
            throw new YouTubeApiException(
                YouTubeApiFailure.UnexpectedResponse,
                "The YouTube API returned an unexpected response.");
        }

        return metadata;
    }

    /// <summary>Sends one API request and returns its body, mapping transport failures.</summary>
    private async Task<string> SendAsync(
        HttpClient client,
        string requestUri,
        string key,
        CancellationToken timeoutToken,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            response = await client.SendAsync(request, timeoutToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            timeoutToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            AppLog.ApiFailed("youtube", "timeout");
            throw new YouTubeApiException(YouTubeApiFailure.Timeout, "The YouTube API request timed out.");
        }
        catch (HttpRequestException)
        {
            AppLog.ApiFailed("youtube", "network failure");
            throw new YouTubeApiException(
                YouTubeApiFailure.NetworkFailure,
                "Could not reach the YouTube API. Check your internet connection.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var failure = YouTubeApiErrors.Classify(response, body);
            AppLog.ApiFailed("youtube", failure.ToString(), (int)response.StatusCode);
            throw new YouTubeApiException(failure, Describe(failure));
        }

        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// True when the resolved channel's handle or custom URL names the requested channel after
    /// case and accent normalization. Never used for channel-ID lookups.
    /// </summary>
    internal static bool MatchesRequestedName(ChannelMetadata metadata, string requested)
    {
        var target = NormalizeForComparison(requested);
        if (target.Length == 0)
        {
            return false;
        }

        if (metadata.Handle is { } handle &&
            string.Equals(NormalizeForComparison(handle), target, StringComparison.Ordinal))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(metadata.CanonicalUrl))
        {
            return false;
        }

        var path = metadata.CanonicalUrl.TrimEnd('/');
        var lastSegment = path[(path.LastIndexOf('/') + 1)..];
        return lastSegment.Length > 0 &&
               string.Equals(NormalizeForComparison(lastSegment), target, StringComparison.Ordinal);
    }

    /// <summary>Lower-cases and removes combining marks so encoded/raw/NFC/NFD names compare equal.</summary>
    internal static string NormalizeForComparison(string value)
    {
        var trimmed = value.Trim().TrimStart('@');
        var decomposed = trimmed.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Removes combining marks while preserving case, for the one diacritics retry.</summary>
    internal static string StripDiacritics(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <inheritdoc/>
    public async Task<bool> TestConnectionAsync(string? apiKey = null, CancellationToken cancellationToken = default)
    {
        var key = string.IsNullOrWhiteSpace(apiKey) ? _secrets.Load().YoutubeApiKey : apiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new YouTubeApiException(
                YouTubeApiFailure.NotConfigured,
                "YouTube API is not configured. Add an API key in Settings.");
        }

        var client = _clientFactory();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(_timeout);

        var requestUri = $"channels?part=snippet&id={Uri.EscapeDataString(ConnectivityTestChannelId)}";

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            response = await client.SendAsync(request, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && linked.IsCancellationRequested)
        {
            AppLog.ApiFailed("youtube-test", "timeout");
            throw new YouTubeApiException(YouTubeApiFailure.Timeout, "The YouTube API connection test timed out.");
        }
        catch (HttpRequestException)
        {
            AppLog.ApiFailed("youtube-test", "network failure");
            throw new YouTubeApiException(
                YouTubeApiFailure.NetworkFailure,
                "Could not reach the YouTube API. Check your internet connection.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var failure = YouTubeApiErrors.Classify(response, body);
            AppLog.ApiFailed("youtube-test", failure.ToString(), (int)response.StatusCode);
            throw new YouTubeApiException(failure, Describe(failure));
        }

        return true;
    }

    /// <summary>Builds the relative request URI for a resolution query.</summary>
    private static string BuildRequestUri(YouTubeChannelQuery query)
    {
        if (query.UsesSearch)
        {
            return $"search?part=snippet&type=channel&maxResults=1&q={Uri.EscapeDataString(query.SearchQuery!)}";
        }

        if (!string.IsNullOrWhiteSpace(query.ChannelId))
        {
            return $"channels?part=snippet&id={Uri.EscapeDataString(query.ChannelId)}";
        }

        if (!string.IsNullOrWhiteSpace(query.ForHandle))
        {
            return $"channels?part=snippet&forHandle={Uri.EscapeDataString(query.ForHandle)}";
        }

        return $"channels?part=snippet&forUsername={Uri.EscapeDataString(query.ForUsername!)}";
    }

    /// <summary>Generic, URL-free, key-free message for a failure reason.</summary>
    private static string Describe(YouTubeApiFailure failure) => failure switch
    {
        YouTubeApiFailure.NotConfigured => "YouTube API is not configured. Add an API key in Settings.",
        YouTubeApiFailure.InvalidKey => "The YouTube API key is invalid or expired. Check it in Settings.",
        YouTubeApiFailure.ApiNotEnabled => "The YouTube Data API is not enabled for this key, or access was denied.",
        YouTubeApiFailure.QuotaExceeded => "The YouTube API daily quota has been reached. Try again tomorrow.",
        YouTubeApiFailure.ChannelNotFound => "No matching channel was found on YouTube.",
        YouTubeApiFailure.UnsupportedUrl => "This URL is not a supported YouTube channel address.",
        YouTubeApiFailure.Timeout => "The YouTube API request timed out. Try again.",
        YouTubeApiFailure.NetworkFailure => "Could not reach the YouTube API. Check your internet connection.",
        _ => "The YouTube API returned an unexpected response. Try again later.",
    };
}
