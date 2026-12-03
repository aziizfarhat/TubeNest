namespace TubeNest.Services.Channels;

/// <summary>
/// One API call that can resolve a parsed channel reference to a channel ID.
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
/// Maps a parsed <see cref="YouTubeChannelReference"/> to an ordered list of API lookups,
/// cheapest and most precise first. Pure and allocation-free so it can be tested without any
/// network or HTTP setup.
/// </summary>
/// <remarks>
/// Official YouTube Data API v3 documentation (checked against
/// <c>developers.google.com/youtube/v3/docs/channels/list</c>):
/// <list type="bullet">
/// <item><c>channels.list?forHandle=</c> resolves a modern <c>@handle</c>.</item>
/// <item><c>channels.list?forUsername=</c> resolves a legacy <c>/user/</c> name.</item>
/// <item><c>search.list?type=channel</c> is the only fallback for a legacy <c>/c/</c> or bare
/// custom name, and consumes the separate, much smaller search quota.</item>
/// </list>
/// The chain never runs a costlier call when a cheaper one already resolved the channel.
/// </remarks>
public static class YouTubeResolutionStrategy
{
    /// <summary>
    /// Builds the ordered resolution attempts for a parsed reference. Returns an empty list when
    /// the reference carries no usable lookup name (for example a malformed custom name).
    /// </summary>
    public static IReadOnlyList<YouTubeChannelQuery> BuildQueries(YouTubeChannelReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        if (reference.Kind == YouTubeReferenceKind.ChannelId)
        {
            return string.IsNullOrWhiteSpace(reference.ChannelId)
                ? Array.Empty<YouTubeChannelQuery>()
                : new[] { new YouTubeChannelQuery(reference.ChannelId, null, null, null) };
        }

        var name = reference.RequestName;
        if (string.IsNullOrWhiteSpace(name))
        {
            return Array.Empty<YouTubeChannelQuery>();
        }

        return reference.Kind switch
        {
            YouTubeReferenceKind.Handle =>
                new[] { new YouTubeChannelQuery(null, name, null, null) },

            // A /user/ address has a dedicated, cheap lookup; search remains the last resort.
            YouTubeReferenceKind.User =>
                new[]
                {
                    new YouTubeChannelQuery(null, null, name, null),
                    new YouTubeChannelQuery(null, null, null, name),
                },

            // A /c/ address or a bare legacy name may be a handle, a legacy username, or only
            // discoverable through search. Try the two cheap exact lookups before search.
            YouTubeReferenceKind.CustomName =>
                new[]
                {
                    new YouTubeChannelQuery(null, name, null, null),
                    new YouTubeChannelQuery(null, null, name, null),
                    new YouTubeChannelQuery(null, null, null, name),
                },

            _ => Array.Empty<YouTubeChannelQuery>(),
        };
    }

    /// <summary>The first, cheapest attempt. Kept for callers that only inspect the primary path.</summary>
    public static YouTubeChannelQuery? BuildQuery(YouTubeChannelReference reference) =>
        BuildQueries(reference).FirstOrDefault();
}
