using System.Text.Json.Serialization;

namespace TubeNest.Models;

/// <summary>
/// A YouTube channel in the personal library.
/// </summary>
/// <remarks>
/// User-editable values live on this type. API-provided values live in <see cref="Metadata"/>.
/// When a user value is empty, the metadata value is used as a fallback for display. An explicit
/// metadata refresh imports the live name, description, handle and channel ID, while notes,
/// category, favorite, sort order, URL and a user-chosen avatar are never touched.
/// </remarks>
public sealed class Channel
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>YouTube channel ID when known. Primary key for duplicate detection.</summary>
    public string? ChannelId { get; set; }

    /// <summary>User-editable display name. Empty means "use the metadata name".</summary>
    public string Name { get; set; } = string.Empty;

    public string? Handle { get; set; }

    /// <summary>Canonical channel URL. Required; used as the fallback identity.</summary>
    public string Url { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Local cached avatar path, relative to the data folder. Filled in Phase 5.</summary>
    public string? ThumbnailPath { get; set; }

    /// <summary>
    /// True when <see cref="ThumbnailPath"/> was downloaded from the channel's YouTube avatar.
    /// A refresh may replace an automatic avatar but never a user-chosen one.
    /// </summary>
    public bool IsAvatarAutomatic { get; set; }

    /// <summary>Category reference, or <c>null</c> for the virtual "Uncategorized" filter.</summary>
    public string? CategoryId { get; set; }

    public bool IsFavorite { get; set; }

    /// <summary>Ordering inside the category context. Persisted in Phase 6.</summary>
    public int SortOrder { get; set; }

    public DateTimeOffset DateAdded { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Free-form personal notes.</summary>
    public string? CustomNotes { get; set; }

    public ChannelMetadata? Metadata { get; set; }

    /// <summary>
    /// True for the fictional channels produced by <c>DevSeedData</c> in Debug builds. Sample
    /// channels are never persisted and never treated as real user data: their actions are
    /// disabled and duplicate detection ignores them.
    /// </summary>
    [JsonIgnore]
    public bool IsSample { get; set; }

    /// <summary>Best available name: user value, then API value, then handle, then URL.</summary>
    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Name))
            {
                return Name;
            }

            if (!string.IsNullOrWhiteSpace(Metadata?.Name))
            {
                return Metadata!.Name!;
            }

            if (!string.IsNullOrWhiteSpace(Handle))
            {
                return Handle!;
            }

            return Url;
        }
    }
}
