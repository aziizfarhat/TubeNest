namespace TubeNest.Models;

/// <summary>
/// Values retrieved from the YouTube Data API. Kept separate from the user-editable
/// fields on <see cref="Channel"/> so an explicit refresh can import them deliberately and
/// user-owned fields (notes, category, favorite, order) stay under the user's control.
/// Populated in Phase 5.
/// </summary>
public sealed class ChannelMetadata
{
    public string? ChannelId { get; set; }

    public string? Name { get; set; }

    public string? Handle { get; set; }

    public string? Description { get; set; }

    /// <summary>Remote avatar URL as returned by the API (not a local cache path).</summary>
    public string? AvatarUrl { get; set; }

    public string? CanonicalUrl { get; set; }

    public DateTimeOffset? RetrievedAt { get; set; }
}
