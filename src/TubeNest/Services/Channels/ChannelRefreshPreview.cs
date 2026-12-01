using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>A user-visible field that an explicit metadata refresh can replace.</summary>
public enum ChannelRefreshField
{
    Name,
    Description,
    Handle,
    ChannelId,
}

/// <summary>
/// One existing, non-empty value that the fresh API metadata would replace. Used by the shell to
/// show the confirmation dialog; nothing has been applied when this is created.
/// </summary>
public sealed record ChannelRefreshFieldChange(
    ChannelRefreshField Field,
    string CurrentValue,
    string NewValue);

/// <summary>
/// Fresh metadata for one channel plus the existing values it would replace. This is an in-memory
/// preview: no channel, file or avatar is touched until it is applied explicitly.
/// </summary>
public sealed class ChannelRefreshPreview
{
    public ChannelRefreshPreview(
        Guid channelId,
        string channelName,
        ChannelMetadata metadata,
        IReadOnlyList<ChannelRefreshFieldChange> changes)
    {
        ChannelId = channelId;
        ChannelName = channelName ?? string.Empty;
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        Changes = changes ?? throw new ArgumentNullException(nameof(changes));
    }

    public Guid ChannelId { get; }

    /// <summary>Display name used by the confirmation dialog title.</summary>
    public string ChannelName { get; }

    /// <summary>Resolved API values, reused by the apply step so refresh makes one API call.</summary>
    public ChannelMetadata Metadata { get; }

    /// <summary>Existing non-empty values that would be overwritten with a different value.</summary>
    public IReadOnlyList<ChannelRefreshFieldChange> Changes { get; }

    public bool HasChanges => Changes.Count > 0;
}

/// <summary>Outcome of resolving metadata for an explicit refresh, before anything is written.</summary>
public readonly record struct ChannelRefreshPreviewResult(
    bool IsSuccess,
    ChannelRefreshPreview? Preview,
    ChannelValidationError Error,
    YouTubeApiFailure? YouTubeFailure = null)
{
    public static ChannelRefreshPreviewResult Success(ChannelRefreshPreview preview) =>
        new(true, preview, ChannelValidationError.None);

    public static ChannelRefreshPreviewResult Fail(ChannelValidationError error) =>
        new(false, null, error);

    public static ChannelRefreshPreviewResult FailMetadata(YouTubeApiFailure failure) =>
        new(false, null, ChannelValidationError.MetadataFailed, failure);
}
