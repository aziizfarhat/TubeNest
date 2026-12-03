using System.Globalization;
using System.Text;

namespace TubeNest.Services.Channels;

/// <summary>Reason a channel URL could not be accepted. Mapped to a localized message by the UI.</summary>
public enum YouTubeUrlError
{
    None,
    Empty,
    NotYouTube,
    UnsupportedScheme,
    Malformed,
    ShortLink,
    Video,
    Playlist,
    Unsupported,
    InvalidHandle,
    InvalidChannelId,
    InvalidUserName,
}

/// <summary>The shape of a supported YouTube channel URL.</summary>
public enum YouTubeReferenceKind
{
    /// <summary><c>youtube.com/@handle</c>.</summary>
    Handle,

    /// <summary><c>youtube.com/channel/UC…</c>.</summary>
    ChannelId,

    /// <summary><c>youtube.com/user/name</c> (legacy username).</summary>
    User,

    /// <summary><c>youtube.com/c/name</c> (legacy custom name).</summary>
    CustomName,
}

/// <summary>A parsed, canonical YouTube channel reference.</summary>
/// <param name="CanonicalUrl">Stable URL written to the library.</param>
/// <param name="NormalizedUrl">
/// Lower-cased form used for duplicate detection when no channel ID is available.
/// </param>
public sealed record YouTubeChannelReference(
    YouTubeReferenceKind Kind,
    string CanonicalUrl,
    string NormalizedUrl,
    string? ChannelId,
    string? Handle)
{
    /// <summary>Primary duplicate key: the channel ID when known, otherwise the normalized URL.</summary>
    public string Identity => ChannelId ?? NormalizedUrl;

    /// <summary>
    /// The handle or legacy user/custom name from the URL, without a leading <c>@</c>.
    /// Used by the API resolution strategy; <c>null</c> for a channel-ID URL.
    /// </summary>
    public string? RequestName
    {
        get
        {
            switch (Kind)
            {
                case YouTubeReferenceKind.Handle:
                    return Handle?.TrimStart('@');
                case YouTubeReferenceKind.User:
                case YouTubeReferenceKind.CustomName:
                    var slash = CanonicalUrl.LastIndexOf('/');
                    return slash >= 0 && slash < CanonicalUrl.Length - 1
                        ? CanonicalUrl[(slash + 1)..]
                        : null;
                default:
                    return null;
            }
        }
    }
}

/// <summary>Outcome of <see cref="YouTubeUrlParser.Parse"/>.</summary>
public readonly record struct YouTubeUrlParseResult(YouTubeChannelReference? Channel, YouTubeUrlError Error)
{
    public bool IsSuccess => Channel is not null;

    public static YouTubeUrlParseResult Success(YouTubeChannelReference channel) => new(channel, YouTubeUrlError.None);

    public static YouTubeUrlParseResult Fail(YouTubeUrlError error) => new(null, error);
}

/// <summary>
/// Pure YouTube channel URL parser. It accepts only the four channel address forms, accepts a
/// missing scheme when the address is clearly YouTube, strips query strings and fragments, and
/// tolerates a known channel tab (<c>/videos</c>, <c>/about</c>, …). Video, short-link, playlist
/// and non-YouTube URLs are rejected with a specific reason. No network access, ever.
/// </summary>
public static class YouTubeUrlParser
{
    /// <summary>Longest accepted handle or legacy name.</summary>
    public const int MaxNameLength = 100;

    /// <summary>A YouTube channel ID is <c>UC</c> followed by 22 characters.</summary>
    public const int ChannelIdLength = 24;

    private static readonly HashSet<string> AllowedTabs = new(StringComparer.OrdinalIgnoreCase)
    {
        "videos",
        "shorts",
        "streams",
        "playlists",
        "community",
        "channels",
        "about",
        "featured",
        "podcasts",
        "releases",
    };

    private static readonly HashSet<string> VideoRoots = new(StringComparer.OrdinalIgnoreCase)
    {
        "watch",
        "shorts",
        "live",
        "embed",
        "v",
        "e",
    };

    /// <summary>
    /// Path roots that belong to YouTube itself. A single such segment (for example
    /// <c>youtube.com/feed</c>) is a site page, never a legacy custom channel name.
    /// </summary>
    private static readonly HashSet<string> ReservedSegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "watch",
        "playlist",
        "shorts",
        "live",
        "embed",
        "v",
        "e",
        "feed",
        "results",
        "channel",
        "c",
        "user",
        "hashtag",
        "premium",
        "account",
        "gaming",
        "music",
        "browse",
        "trending",
        "explore",
        "subscriptions",
        "history",
        "library",
        "upload",
        "create",
        "studio",
        "kids",
        "signin",
        "logout",
        "redirect",
        "oembed",
        "attribution_link",
        "about",
        "videos",
        "streams",
        "community",
        "channels",
        "featured",
        "podcasts",
        "releases",
        "t",
        "yt",
        "api",
        "sw.js",
        "robots.txt",
        "sitemap.xml",
        "favicon.ico",
        "manifest.json",
        "reporthistory",
        "paid_memberships",
        "redeem",
        "activate",
        "new",
        "howyoutubeworks",
        "creators",
        "ads",
        "jobs",
        "press",
        "testtube",
    };

    /// <summary>
    /// Normalizes a user-entered handle to <c>@name</c>, or returns <c>null</c> when it is empty
    /// or invalid. Handles are stored with their leading <c>@</c> and original casing.
    /// </summary>
    public static string? NormalizeHandle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith('@'))
        {
            trimmed = trimmed[1..];
        }

        trimmed = DecodeAndCompose(trimmed);
        return IsValidName(trimmed) ? "@" + trimmed : null;
    }

    /// <summary>True when the value is a non-empty, valid handle (with or without the <c>@</c>).</summary>
    public static bool IsValidHandle(string? value) => NormalizeHandle(value) is not null;

    /// <summary>Parses any supported form. Never throws on malformed input.</summary>
    public static YouTubeUrlParseResult Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Empty);
        }

        var trimmed = input.Trim();
        if (!TryCreateUri(trimmed, out var uri, out var error))
        {
            return YouTubeUrlParseResult.Fail(error);
        }

        return ParseCore(uri);
    }

    /// <summary>
    /// True only for an absolute <c>http</c>/<c>https</c> URL on a YouTube domain with a default
    /// port and no embedded credentials. The launcher uses this before opening a stored URL, so a
    /// hand-edited or malicious library can never start another program or scheme.
    /// </summary>
    public static bool TryCreateLaunchUri(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed))
        {
            return false;
        }

        if (!IsHttp(parsed) || !IsYouTubeHost(parsed.Host) || !parsed.IsDefaultPort)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    private static bool TryCreateUri(string input, out Uri uri, out YouTubeUrlError error)
    {
        uri = null!;

        if (Uri.TryCreate(input, UriKind.Absolute, out var absolute))
        {
            if (!IsHttp(absolute))
            {
                error = YouTubeUrlError.UnsupportedScheme;
                return false;
            }

            error = YouTubeUrlError.None;
            uri = absolute;
            return true;
        }

        // A pasted address such as "youtube.com/@name" has no scheme. Only add one when the
        // remainder is unambiguously a YouTube address; anything else is not a YouTube URL.
        if (LooksLikeYouTubeAddress(input) &&
            Uri.TryCreate("https://" + input, UriKind.Absolute, out var prefixed))
        {
            if (!IsHttp(prefixed))
            {
                error = YouTubeUrlError.UnsupportedScheme;
                return false;
            }

            error = YouTubeUrlError.None;
            uri = prefixed;
            return true;
        }

        error = YouTubeUrlError.NotYouTube;
        return false;
    }

    private static YouTubeUrlParseResult ParseCore(Uri uri)
    {
        if (!uri.IsDefaultPort)
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Malformed);
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Malformed);
        }

        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        if (host == "youtu.be")
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.ShortLink);
        }

        if (!IsYouTubeHost(host))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.NotYouTube);
        }

        // Percent-decoding before dispatch means an encoded reserved root (%77atch) can never be
        // mistaken for a legacy custom name, and encoded handles/names compare as their real text.
        var segments = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(DecodeAndCompose)
            .ToArray();

        if (segments.Length == 0)
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Unsupported);
        }

        var head = segments[0];

        if (VideoRoots.Contains(head))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Video);
        }

        if (head.Equals("playlist", StringComparison.OrdinalIgnoreCase))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Playlist);
        }

        if (head.StartsWith('@'))
        {
            return ParseHandle(head[1..], segments);
        }

        if (head.Equals("channel", StringComparison.OrdinalIgnoreCase))
        {
            return ParseChannel(segments);
        }

        if (head.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            return ParseLegacy(segments, "user", YouTubeReferenceKind.User);
        }

        if (head.Equals("c", StringComparison.OrdinalIgnoreCase))
        {
            return ParseLegacy(segments, "c", YouTubeReferenceKind.CustomName);
        }

        // A single non-reserved segment is the legacy "custom name" address form, the same
        // shape as /c/name but without the /c/ prefix (for example youtube.com/gabby16bit).
        if (!ReservedSegments.Contains(head) && HasOnlyAllowedTab(segments, 1))
        {
            return ParseCustomName(head, "");
        }

        if (segments.Length <= 2 && !ReservedSegments.Contains(head))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.InvalidUserName);
        }

        return YouTubeUrlParseResult.Fail(YouTubeUrlError.Unsupported);
    }

    private static YouTubeUrlParseResult ParseHandle(string rawHandle, string[] segments)
    {
        if (!IsValidName(rawHandle))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.InvalidHandle);
        }

        if (!HasOnlyAllowedTab(segments, 1))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Unsupported);
        }

        var handle = "@" + rawHandle;
        return YouTubeUrlParseResult.Success(new YouTubeChannelReference(
            YouTubeReferenceKind.Handle,
            "https://www.youtube.com/" + handle,
            "https://www.youtube.com/@" + rawHandle.ToLowerInvariant(),
            ChannelId: null,
            Handle: handle));
    }

    private static YouTubeUrlParseResult ParseChannel(string[] segments)
    {
        if (segments.Length < 2 || !IsValidChannelId(segments[1]))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.InvalidChannelId);
        }

        if (!HasOnlyAllowedTab(segments, 2))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Unsupported);
        }

        var channelId = segments[1];
        var canonical = "https://www.youtube.com/channel/" + channelId;
        return YouTubeUrlParseResult.Success(new YouTubeChannelReference(
            YouTubeReferenceKind.ChannelId,
            canonical,
            canonical,
            channelId,
            Handle: null));
    }

    private static YouTubeUrlParseResult ParseCustomName(string name, string segmentName)
    {
        if (!IsValidName(name))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.InvalidUserName);
        }

        var path = string.IsNullOrEmpty(segmentName)
            ? name
            : segmentName + "/" + name;

        return YouTubeUrlParseResult.Success(new YouTubeChannelReference(
            YouTubeReferenceKind.CustomName,
            "https://www.youtube.com/" + path,
            "https://www.youtube.com/" + path.ToLowerInvariant(),
            ChannelId: null,
            Handle: null));
    }

    private static YouTubeUrlParseResult ParseLegacy(
        string[] segments,
        string segmentName,
        YouTubeReferenceKind kind)
    {
        if (segments.Length < 2 || !IsValidName(segments[1]))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.InvalidUserName);
        }

        if (!HasOnlyAllowedTab(segments, 2))
        {
            return YouTubeUrlParseResult.Fail(YouTubeUrlError.Unsupported);
        }

        var name = segments[1];
        return YouTubeUrlParseResult.Success(new YouTubeChannelReference(
            kind,
            "https://www.youtube.com/" + segmentName + "/" + name,
            "https://www.youtube.com/" + segmentName + "/" + name.ToLowerInvariant(),
            ChannelId: null,
            Handle: null));
    }

    private static bool HasOnlyAllowedTab(string[] segments, int firstTabIndex)
    {
        if (segments.Length <= firstTabIndex)
        {
            return true;
        }

        return segments.Length == firstTabIndex + 1 && AllowedTabs.Contains(segments[firstTabIndex]);
    }

    private static bool IsValidName(string value) =>
        value.Length is > 0 and <= MaxNameLength &&
        value.All(character =>
            char.IsLetterOrDigit(character)
            || character is '_' or '.' or '-'
            || CharUnicodeInfo.GetUnicodeCategory(character)
                is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark);

    /// <summary>
    /// Percent-decodes a path segment and composes it to NFC. Both the encoded and raw forms of
    /// a handle or legacy name therefore yield the same stored text and duplicate identity.
    /// </summary>
    private static string DecodeAndCompose(string value)
    {
        if (value.IndexOf('%') >= 0)
        {
            try
            {
                value = Uri.UnescapeDataString(value);
            }
            catch (ArgumentException)
            {
                // Leave a malformed escape sequence untouched; validation decides its fate.
            }
            catch (UriFormatException)
            {
                // Same: an undecodable segment is simply not a valid name.
            }
        }

        return value.Normalize(NormalizationForm.FormC);
    }

    private static bool IsValidChannelId(string value)
    {
        if (value.Length != ChannelIdLength ||
            !value.StartsWith("UC", StringComparison.Ordinal))
        {
            return false;
        }

        return value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
    }

    private static bool IsHttp(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
        uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private static bool IsYouTubeHost(string host)
    {
        host = host.TrimEnd('.').ToLowerInvariant();
        return host == "youtube.com" ||
               host.EndsWith(".youtube.com", StringComparison.Ordinal) ||
               host == "youtu.be";
    }

    private static bool LooksLikeYouTubeAddress(string value)
    {
        var lower = value.ToLowerInvariant();
        return lower.StartsWith("youtube.com/", StringComparison.Ordinal) ||
               lower.StartsWith("www.youtube.com/", StringComparison.Ordinal) ||
               lower.StartsWith("m.youtube.com/", StringComparison.Ordinal) ||
               lower.StartsWith("music.youtube.com/", StringComparison.Ordinal) ||
               lower.StartsWith("youtu.be/", StringComparison.Ordinal);
    }
}
