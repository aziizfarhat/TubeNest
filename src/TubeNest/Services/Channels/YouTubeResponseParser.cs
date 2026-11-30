using System.Text.Json;
using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>Result of parsing an API body. Distinguishes an empty result from a malformed body.</summary>
internal enum YouTubeParseOutcome
{
    /// <summary>A usable item was parsed.</summary>
    Success,

    /// <summary>The JSON was valid but contained no matching resource.</summary>
    Empty,

    /// <summary>The body was not valid JSON or did not have the expected shape.</summary>
    Malformed,
}

/// <summary>
/// Parses YouTube Data API response bodies into <see cref="ChannelMetadata"/>.
/// Kept separate from the HTTP layer so response handling is testable without a network.
/// </summary>
internal static class YouTubeResponseParser
{
    /// <summary>Parses a <c>channels.list</c> response.</summary>
    public static YouTubeParseOutcome ParseChannel(string? json, out ChannelMetadata? metadata)
    {
        metadata = null;

        if (!TryGetItems(json, out var items))
        {
            return YouTubeParseOutcome.Malformed;
        }

        if (items.GetArrayLength() == 0)
        {
            return YouTubeParseOutcome.Empty;
        }

        var item = items[0];
        if (item.ValueKind != JsonValueKind.Object)
        {
            return YouTubeParseOutcome.Malformed;
        }

        if (!item.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String)
        {
            return YouTubeParseOutcome.Malformed;
        }

        var channelId = id.GetString();
        if (string.IsNullOrWhiteSpace(channelId))
        {
            return YouTubeParseOutcome.Malformed;
        }

        item.TryGetProperty("snippet", out var snippet);
        var isObject = snippet.ValueKind == JsonValueKind.Object;

        var title = isObject ? GetString(snippet, "title") : null;
        var description = isObject ? GetString(snippet, "description") : null;
        var customUrl = isObject ? GetString(snippet, "customUrl") ?? GetString(snippet, "handle") : null;
        var avatarUrl = isObject ? GetThumbnailUrl(snippet) : null;

        var handle = NormalizeHandle(customUrl);

        metadata = new ChannelMetadata
        {
            ChannelId = channelId,
            Name = string.IsNullOrWhiteSpace(title) ? null : title.Trim(),
            Handle = handle,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            AvatarUrl = avatarUrl,
            CanonicalUrl = handle is not null
                ? "https://www.youtube.com/" + handle
                : "https://www.youtube.com/channel/" + channelId,
            RetrievedAt = DateTimeOffset.UtcNow,
        };

        return YouTubeParseOutcome.Success;
    }

    /// <summary>Parses a <c>search.list</c> response and returns the first channel ID.</summary>
    public static YouTubeParseOutcome ParseSearchChannelId(string? json, out string? channelId)
    {
        channelId = null;

        if (!TryGetItems(json, out var items))
        {
            return YouTubeParseOutcome.Malformed;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("id", out var id) ||
                id.ValueKind != JsonValueKind.Object ||
                !id.TryGetProperty("channelId", out var value) ||
                value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var found = value.GetString();
            if (!string.IsNullOrWhiteSpace(found))
            {
                channelId = found;
                return YouTubeParseOutcome.Success;
            }
        }

        return YouTubeParseOutcome.Empty;
    }

    private static bool TryGetItems(string? json, out JsonElement items)
    {
        items = default;

        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("items", out var value) ||
                value.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            // Clone so the element survives the JsonDocument's disposal.
            items = value.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? GetString(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object ||
            !parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    private static string? GetThumbnailUrl(JsonElement snippet)
    {
        if (snippet.ValueKind != JsonValueKind.Object ||
            !snippet.TryGetProperty("thumbnails", out var thumbnails) ||
            thumbnails.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var size in new[] { "high", "medium", "standard", "default" })
        {
            if (!thumbnails.TryGetProperty(size, out var thumbnail) ||
                thumbnail.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var url = GetString(thumbnail, "url");
            if (!string.IsNullOrWhiteSpace(url))
            {
                return url.Trim();
            }
        }

        return null;
    }

    private static string? NormalizeHandle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (!trimmed.StartsWith('@'))
        {
            trimmed = "@" + trimmed;
        }

        return YouTubeUrlParser.IsValidHandle(trimmed) ? trimmed : null;
    }
}
