namespace TubeNest.Models;

/// <summary>
/// The user-editable values collected by the add/edit channel dialog. A draft is validated and
/// applied by <c>ChannelManager</c>; it never carries API metadata, so a manual edit can never
/// overwrite values later refreshed from YouTube.
/// </summary>
public sealed class ChannelDraft
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The channel URL exactly as typed. Parsed and normalized by the manager.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Optional handle. When empty, the handle derived from the URL is used.</summary>
    public string? Handle { get; set; }

    public string? Description { get; set; }

    /// <summary>Free-form personal notes.</summary>
    public string? Notes { get; set; }

    /// <summary>Category reference, or <c>null</c> for Uncategorized.</summary>
    public string? CategoryId { get; set; }

    /// <summary>
    /// Absolute path of a local image to import into the avatar cache, or <c>null</c> to keep the
    /// current avatar. The original file name is never reused.
    /// </summary>
    public string? AvatarSourcePath { get; set; }

    /// <summary>True when the user removed the current avatar without choosing a replacement.</summary>
    public bool RemoveAvatar { get; set; }
}
