namespace TubeNest.Services.Channels;

/// <summary>
/// The cheapest API call that resolves a parsed channel reference to a channel ID.
/// Built by <see cref="YouTubeResolutionStrategy"/> from the parser's reference kind.
/// </summary>
/// <param name="ChannelId">Use <c>channels.list?id=…</c> when set.</param>
/// <param name="ForHandle">Use <c>channels.list?forHandle=…</c> when set (without the leading @).</param>
/// <param name="ForUsername">Use <c>channels.list?forUsername=…</c> when set.</param>
/// <param name="SearchQuery">Use <c>search.list?q=…</c> when set (separate quota bucket).</param>
public sealed record YouTubeChannelQuery(
    string? ChannelId,
    string? ForHandle,
    string? ForUsername,
    string? SearchQuery)
{
    /// <summary>True when this query costs the scarce search-list quota bucket.</summary>
    public bool UsesSearch => SearchQuery is not null;

    /// <summary>Human-readable description of the chosen path, for diagnostics and UI hints.</summary>
    public string StrategyDescription => ChannelId is not null
        ? "channels.list?id"
        : ForHandle is not null
            ? "channels.list?forHandle"
            : ForUsername is not null
                ? "channels.list?forUsername"
                : UsesSearch
                    ? "search.list (quota-limited)"
                    : "unknown";
}

/// <summary>
/// Maps a parsed <see cref="YouTubeChannelReference"/> to its cheapest API resolution path.
/// Pure and allocation-free so it can be tested without any network or HTTP setup.
/// </summary>
public static class YouTubeResolutionStrategy
{
    /// <summary>
    /// Builds the resolution query for a parsed reference, or <c>null</c> when the reference
    /// carries no usable lookup name (for example a malformed custom name).
    /// </summary>
    public static YouTubeChannelQuery? BuildQuery(YouTubeChannelReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        switch (reference.Kind)
        {
            case YouTubeReferenceKind.ChannelId
                when !string.IsNullOrWhiteSpace(reference.ChannelId):
                return new YouTubeChannelQuery(reference.ChannelId, null, null, null);

            case YouTubeReferenceKind.Handle
                when !string.IsNullOrWhiteSpace(reference.RequestName):
                return new YouTubeChannelQuery(null, reference.RequestName, null, null);

            case YouTubeReferenceKind.User
                when !string.IsNullOrWhiteSpace(reference.RequestName):
                return new YouTubeChannelQuery(null, null, reference.RequestName, null);

            case YouTubeReferenceKind.CustomName
                when !string.IsNullOrWhiteSpace(reference.RequestName):
                return new YouTubeChannelQuery(null, null, null, reference.RequestName);

            default:
                return null;
        }
    }
}
