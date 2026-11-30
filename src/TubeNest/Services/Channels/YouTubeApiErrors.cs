using System.Net;
using System.Text.Json;

namespace TubeNest.Services.Channels;

/// <summary>
/// Classifies a failed YouTube Data API response into a <see cref="YouTubeApiFailure"/>.
/// Inspects only the HTTP status and the structured error body; it never includes the
/// request URL, query parameters or the API key in any output.
/// </summary>
/// <remarks>
/// The YouTube Data API returns two error shapes:
/// <list type="bullet">
/// <item>Legacy: <c>error.errors[].reason</c> with values like <c>badRequest</c>, <c>forbidden</c>, <c>quotaExceeded</c>.</item>
/// <item>Modern AIP-193: <c>error.details[].reason</c> with values like <c>API_KEY_INVALID</c>, <c>ACCESS_DENIED</c>, <c>SERVICE_DISABLED</c>.</item>
/// </list>
/// Both are supported because either may appear depending on the failure mode.
/// </remarks>
internal static class YouTubeApiErrors
{
    /// <summary>Maps a failed response to a failure reason. Never throws on malformed bodies.</summary>
    public static YouTubeApiFailure Classify(HttpResponseMessage response, string? body)
    {
        ArgumentNullException.ThrowIfNull(response);

        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest: // 400
                return ClassifyBadRequest(body);

            case HttpStatusCode.Forbidden: // 403
                return ClassifyForbidden(body);

            case HttpStatusCode.NotFound: // 404
                return YouTubeApiFailure.ChannelNotFound;

            case HttpStatusCode.TooManyRequests: // 429
                return YouTubeApiFailure.QuotaExceeded;

            default:
                // 5xx and anything else: we cannot safely map it, so report an unexpected response.
                return YouTubeApiFailure.UnexpectedResponse;
        }
    }

    private static YouTubeApiFailure ClassifyBadRequest(string? body)
    {
        if (ContainsReason(body, "API_KEY_INVALID") ||
            ContainsReason(body, "keyInvalid") ||
            ContainsReason(body, "keyExpired"))
        {
            return YouTubeApiFailure.InvalidKey;
        }

        // invalidCriteria / invalidFilters mean our request was malformed (unsupported combination).
        if (ContainsReason(body, "invalidCriteria") ||
            ContainsReason(body, "invalidFilters") ||
            ContainsReason(body, "incompatibleParameters"))
        {
            return YouTubeApiFailure.UnsupportedUrl;
        }

        return YouTubeApiFailure.UnexpectedResponse;
    }

    private static YouTubeApiFailure ClassifyForbidden(string? body)
    {
        if (ContainsReason(body, "quotaExceeded"))
        {
            return YouTubeApiFailure.QuotaExceeded;
        }

        if (ContainsReason(body, "ACCESS_DENIED") ||
            ContainsReason(body, "forbidden") ||
            ContainsReason(body, "accessNotConfigured") ||
            ContainsReason(body, "SERVICE_DISABLED"))
        {
            return YouTubeApiFailure.ApiNotEnabled;
        }

        return YouTubeApiFailure.ApiNotEnabled;
    }

    /// <summary>
    /// True when the JSON body contains an error detail or legacy error with one of the
    /// given reason strings. Returns false (never throws) on malformed JSON.
    /// </summary>
    private static bool ContainsReason(string? body, string reason)
    {
        if (string.IsNullOrWhiteSpace(body) || string.IsNullOrWhiteSpace(reason))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(body);

            // Modern AIP-193 shape: error.details[].reason
            if (document.RootElement.TryGetProperty("error", out var error) &&
                error.TryGetProperty("details", out var details) &&
                details.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in details.EnumerateArray())
                {
                    if (detail.ValueKind == JsonValueKind.Object &&
                        detail.TryGetProperty("reason", out var detailReason) &&
                        detailReason.ValueKind == JsonValueKind.String &&
                        string.Equals(detailReason.GetString(), reason, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            // Legacy shape: error.errors[].reason
            if (error.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in errors.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object &&
                        entry.TryGetProperty("reason", out var entryReason) &&
                        entryReason.ValueKind == JsonValueKind.String &&
                        string.Equals(entryReason.GetString(), reason, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Malformed JSON: fall through to status-code-only classification.
        }

        return false;
    }
}
