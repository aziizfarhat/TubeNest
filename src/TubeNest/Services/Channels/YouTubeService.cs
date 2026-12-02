using System.Net;
using System.Net.Http;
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

        var query = YouTubeResolutionStrategy.BuildQuery(parsed.Channel!);
        if (query is null)
        {
            throw new YouTubeApiException(
                YouTubeApiFailure.UnsupportedUrl,
                "This URL cannot be resolved through the YouTube API.");
        }

        var requestUri = BuildRequestUri(query);
        var client = _clientFactory();

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(_timeout);

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            response = await client.SendAsync(request, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && linked.IsCancellationRequested)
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

        var json = await response.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);

        ChannelMetadata? metadata;
        if (query.UsesSearch)
        {
            // search.list returns channel IDs; resolve the ID with a second, cheap channels.list call.
            var outcome = YouTubeResponseParser.ParseSearchChannelId(json, out var channelId);
            if (outcome == YouTubeParseOutcome.Malformed)
            {
                AppLog.ApiFailed("youtube", "unexpected response");
                throw new YouTubeApiException(
                    YouTubeApiFailure.UnexpectedResponse,
                    "The YouTube API returned an unexpected response.");
            }

            if (channelId is null)
            {
                throw new YouTubeApiException(
                    YouTubeApiFailure.ChannelNotFound,
                    "No matching channel was found on YouTube.");
            }

            metadata = await ResolveByIdAsync(channelId, key, linked.Token).ConfigureAwait(false);
        }
        else
        {
            var outcome = YouTubeResponseParser.ParseChannel(json, out metadata);
            if (outcome == YouTubeParseOutcome.Malformed)
            {
                AppLog.ApiFailed("youtube", "unexpected response");
                throw new YouTubeApiException(
                    YouTubeApiFailure.UnexpectedResponse,
                    "The YouTube API returned an unexpected response.");
            }

            if (metadata is null)
            {
                throw new YouTubeApiException(
                    YouTubeApiFailure.ChannelNotFound,
                    "No matching channel was found on YouTube.");
            }
        }

        return metadata;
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

    /// <summary>Second-pass resolution by channel ID after a search.list hit.</summary>
    private async Task<ChannelMetadata> ResolveByIdAsync(
        string channelId,
        string key,
        CancellationToken cancellationToken)
    {
        var requestUri = $"channels?part=snippet&id={Uri.EscapeDataString(channelId)}";
        var client = _clientFactory();

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("x-goog-api-key", key);
            response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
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

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var outcome = YouTubeResponseParser.ParseChannel(json, out var metadata);
        if (outcome == YouTubeParseOutcome.Malformed)
        {
            AppLog.ApiFailed("youtube", "unexpected response");
            throw new YouTubeApiException(
                YouTubeApiFailure.UnexpectedResponse,
                "The YouTube API returned an unexpected response.");
        }

        return metadata ?? throw new YouTubeApiException(
            YouTubeApiFailure.ChannelNotFound,
            "No matching channel was found on YouTube.");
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
