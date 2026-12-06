using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;

namespace TubeNest.Services.Channels;

/// <summary>
/// Owns manual channel management: validation, duplicate detection, avatar import, category and
/// favorite changes, deletion, and persistence. API metadata is kept in <see cref="Channel.Metadata"/>.
/// Adding a channel only fills user values that are empty; an explicit metadata refresh imports the
/// live name, description, handle and channel ID while leaving notes, category, favorite, sort order,
/// URL and user-chosen avatars untouched.
/// </summary>
/// <remarks>
/// Sample channels (Debug builds) are read-only to this manager: they are not real user data and
/// are filtered out before anything reaches <c>channels.json</c>.
/// </remarks>
public sealed class ChannelManager
{
    /// <summary>Longest accepted display name.</summary>
    public const int MaxNameLength = 120;

    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly ChannelLibraryPersistence _persistence;
    private readonly AvatarCache _avatars;
    private readonly IYouTubeService? _youtube;
    private readonly IAvatarDownloader? _avatarDownloader;

    public ChannelManager(
        ChannelLibrary library,
        CategoryCatalog catalog,
        ChannelLibraryPersistence persistence,
        AvatarCache avatars,
        IYouTubeService? youtube = null,
        IAvatarDownloader? avatarDownloader = null)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
        _avatars = avatars ?? throw new ArgumentNullException(nameof(avatars));
        _youtube = youtube;
        _avatarDownloader = avatarDownloader;
    }

    /// <summary>
    /// Raised after a property-only change (edit, favorite, category). Collection changes
    /// (create, delete) are already announced by <see cref="ChannelLibrary"/>.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>The last write failure, or <c>null</c>. Writes never throw on the UI thread.</summary>
    public Exception? LastError => _persistence.LastError;

    /// <summary>Categories in display order, for the editor and the change-category dialog.</summary>
    public IReadOnlyList<Category> Categories => _catalog.Categories;

    public Channel? FindChannel(Guid id) => _library.FirstOrDefault(channel => channel.Id == id);

    /// <summary>Validates, imports the optional avatar, and adds a new real channel.</summary>
    public Task<ChannelSaveResult> CreateAsync(
        ChannelDraft draft,
        CancellationToken cancellationToken = default) =>
        CreateAsync(draft, metadata: null, cancellationToken);

    /// <summary>
    /// Adds a new channel, optionally with metadata already resolved by the editor's preview
    /// flow. The API channel ID is used for duplicate detection when present.
    /// </summary>
    public async Task<ChannelSaveResult> CreateAsync(
        ChannelDraft draft,
        ChannelMetadata? metadata,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var normalized = Normalize(draft);
        var basicError = ValidateBasics(normalized);
        if (basicError != ChannelValidationError.None)
        {
            return ChannelSaveResult.Fail(basicError);
        }

        var parsed = YouTubeUrlParser.Parse(normalized.Url);
        if (!parsed.IsSuccess)
        {
            return ChannelSaveResult.Fail(MapUrlError(parsed.Error));
        }

        var reference = parsed.Channel!;
        var resolvedChannelId = string.IsNullOrWhiteSpace(metadata?.ChannelId)
            ? reference.ChannelId
            : metadata!.ChannelId;

        var duplicate = FindDuplicate(reference, resolvedChannelId, excludeId: null);
        if (duplicate is not null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.Duplicate, duplicate.DisplayName);
        }

        if (!IsKnownCategory(normalized.CategoryId))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound);
        }

        string? thumbnailPath = null;
        if (!string.IsNullOrWhiteSpace(normalized.AvatarSourcePath))
        {
            var import = await _avatars.ImportAsync(normalized.AvatarSourcePath, cancellationToken)
                .ConfigureAwait(true);
            if (!import.IsSuccess)
            {
                return ChannelSaveResult.Fail(MapAvatarError(import.Error));
            }

            thumbnailPath = import.RelativePath;
        }

        var channel = new Channel
        {
            Id = Guid.NewGuid(),
            ChannelId = resolvedChannelId,
            Name = normalized.Name,
            Handle = normalized.Handle ?? reference.Handle,
            Url = reference.CanonicalUrl,
            Description = normalized.Description,
            CustomNotes = normalized.Notes,
            ThumbnailPath = thumbnailPath,
            // A user-selected local image is never replaced by a later metadata refresh.
            IsAvatarAutomatic = false,
            CategoryId = normalized.CategoryId,
            DateAdded = DateTimeOffset.UtcNow,
            SortOrder = NextSortOrder(),
        };

        if (metadata is not null)
        {
            await ApplyMetadataAsync(
                    channel,
                    metadata,
                    overwriteUserValues: false,
                    cancellationToken)
                .ConfigureAwait(true);
        }

        _library.Add(channel);
        if (!await FlushAndReportAsync(cancellationToken).ConfigureAwait(true))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        return ChannelSaveResult.Success(channel);
    }

    /// <summary>Updates user values while leaving <see cref="Channel.Metadata"/> untouched.</summary>
    public async Task<ChannelSaveResult> UpdateAsync(
        Guid id,
        ChannelDraft draft,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var channel = FindChannel(id);
        if (channel is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var normalized = Normalize(draft);
        var basicError = ValidateBasics(normalized);
        if (basicError != ChannelValidationError.None)
        {
            return ChannelSaveResult.Fail(basicError);
        }

        var parsed = YouTubeUrlParser.Parse(normalized.Url);
        if (!parsed.IsSuccess)
        {
            return ChannelSaveResult.Fail(MapUrlError(parsed.Error));
        }

        var reference = parsed.Channel!;
        var duplicate = FindDuplicate(reference, reference.ChannelId, excludeId: channel.Id);
        if (duplicate is not null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.Duplicate, duplicate.DisplayName);
        }

        if (!IsKnownCategory(normalized.CategoryId))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound);
        }

        var oldThumbnail = channel.ThumbnailPath;
        string? replacementThumbnail = null;
        var removeThumbnail = normalized.RemoveAvatar;

        if (!string.IsNullOrWhiteSpace(normalized.AvatarSourcePath))
        {
            var import = await _avatars.ImportAsync(normalized.AvatarSourcePath, cancellationToken)
                .ConfigureAwait(true);
            if (!import.IsSuccess)
            {
                return ChannelSaveResult.Fail(MapAvatarError(import.Error));
            }

            replacementThumbnail = import.RelativePath;
            removeThumbnail = false;
        }

        var identityChanged = !string.Equals(
            CurrentIdentity(channel),
            reference.Identity,
            StringComparison.Ordinal);

        channel.Name = normalized.Name;
        channel.Url = reference.CanonicalUrl;
        channel.Handle = normalized.Handle ?? reference.Handle;
        channel.Description = normalized.Description;
        channel.CustomNotes = normalized.Notes;
        channel.CategoryId = normalized.CategoryId;

        if (identityChanged)
        {
            // The metadata belongs to the previous channel; keeping it would mislabel the new one.
            channel.ChannelId = reference.ChannelId;
            channel.Metadata = null;
        }
        else if (reference.ChannelId is not null)
        {
            channel.ChannelId = reference.ChannelId;
        }

        if (replacementThumbnail is not null)
        {
            channel.ThumbnailPath = replacementThumbnail;
        }
        else if (removeThumbnail)
        {
            channel.ThumbnailPath = null;
        }

        await _persistence.SaveSnapshotAsync(cancellationToken).ConfigureAwait(true);
        if (_persistence.LastError is not null)
        {
            // The in-memory edit is kept for the unsaved-changes banner, but the old avatar is
            // still the last value that reached the disk and must not be deleted.
            Changed?.Invoke(this, EventArgs.Empty);
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        // Only the final persisted state decides whether the old file is still in use. This keeps
        // a hash-named remote avatar that another channel still references.
        DeleteAvatarIfUnreferenced(oldThumbnail);

        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(channel);
    }

    /// <summary>
    /// Resolves the live metadata for a channel without changing anything. The result lists every
    /// existing, non-empty value that a later apply would replace, so the shell can ask first.
    /// </summary>
    public async Task<ChannelRefreshPreviewResult> PrepareRefreshAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var channel = FindChannel(id);
        if (channel is null)
        {
            return ChannelRefreshPreviewResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelRefreshPreviewResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_youtube is null || !_youtube.IsConfigured)
        {
            return ChannelRefreshPreviewResult.FailMetadata(YouTubeApiFailure.NotConfigured);
        }

        ChannelMetadata metadata;
        try
        {
            metadata = await _youtube.ResolveChannelAsync(channel.Url, cancellationToken).ConfigureAwait(true);
        }
        catch (YouTubeApiException exception)
        {
            return ChannelRefreshPreviewResult.FailMetadata(exception.Failure);
        }

        return ChannelRefreshPreviewResult.Success(new ChannelRefreshPreview(
            channel.Id,
            channel.DisplayName,
            metadata,
            ComputeChanges(channel, metadata)));
    }

    /// <summary>
    /// Applies a prepared refresh: imports the live name, description, handle and channel ID,
    /// downloads a replaceable avatar, persists one snapshot and announces the change. Notes,
    /// category, favorite, sort order, URL and user-chosen avatars are preserved.
    /// </summary>
    public async Task<ChannelSaveResult> ApplyRefreshAsync(
        ChannelRefreshPreview preview,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preview);

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var channel = FindChannel(preview.ChannelId);
        if (channel is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var previousThumbnail = channel.ThumbnailPath;
        var complete = await ApplyMetadataAsync(
                channel,
                preview.Metadata,
                overwriteUserValues: true,
                cancellationToken)
            .ConfigureAwait(true);

        await _persistence.SaveSnapshotAsync(cancellationToken).ConfigureAwait(true);

        // The previous automatic avatar is removed only when the save succeeded and no other
        // channel still points at the same file.
        if (_persistence.LastError is not null)
        {
            Changed?.Invoke(this, EventArgs.Empty);
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        DeleteAvatarIfUnreferenced(previousThumbnail);

        Changed?.Invoke(this, EventArgs.Empty);
        return complete
            ? ChannelSaveResult.Success(channel)
            : ChannelSaveResult.Partial(channel);
    }

    /// <summary>Removes a real channel and its cached avatar. Sample channels are protected.</summary>
    public async Task<ChannelSaveResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var channel = FindChannel(id);
        if (channel is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var thumbnail = channel.ThumbnailPath;
        _library.Remove(channel);
        if (!await FlushAndReportAsync(cancellationToken).ConfigureAwait(true))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        // A cached remote avatar can be shared by several channels (the file name is a hash), so
        // the file only disappears once the final persisted state no longer references it.
        DeleteAvatarIfUnreferenced(thumbnail);

        return ChannelSaveResult.Success(channel);
    }

    /// <summary>Flips the favorite flag and queues a snapshot write.</summary>
    public ChannelSaveResult ToggleFavorite(Guid id)
    {
        var channel = FindChannel(id);
        if (channel is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        channel.IsFavorite = !channel.IsFavorite;
        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(channel);
    }

    /// <summary>Moves a channel to another category (<c>null</c> = Uncategorized).</summary>
    public ChannelSaveResult ChangeCategory(Guid id, string? categoryId)
    {
        var channel = FindChannel(id);
        if (channel is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (channel.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (!IsKnownCategory(categoryId))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        channel.CategoryId = categoryId;
        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(channel);
    }

    /// <summary>
    /// Reorders a real channel relative to another channel in the current view. The visible subset
    /// is permuted inside the global ranking, so channels hidden by a filter keep their relative
    /// order. Only the Personalized order exposes this operation; the caller checks that.
    /// </summary>
    public ChannelSaveResult Reorder(
        Guid movedId,
        Guid targetId,
        bool placeAfter,
        IReadOnlyCollection<Guid> visibleIds)
    {
        ArgumentNullException.ThrowIfNull(visibleIds);

        var moved = FindChannel(movedId);
        if (moved is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (moved.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        var target = FindChannel(targetId);
        if (target is null)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (target.IsSample)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        if (!ChannelRanking.Reorder(_library, visibleIds, movedId, targetId, placeAfter))
        {
            return ChannelSaveResult.Success(moved);
        }

        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(moved);
    }

    /// <summary>
    /// Moves one or more real channels to a slot in the visible order. The target is an index in
    /// the visible sequence with the moved channels removed; the group keeps its relative order and
    /// lands consecutively there. One snapshot save covers the whole operation.
    /// </summary>
    public ChannelSaveResult MoveChannelsToSlot(
        IReadOnlyCollection<Guid> movedIds,
        int slot,
        IReadOnlyCollection<Guid> visibleIds)
    {
        ArgumentNullException.ThrowIfNull(movedIds);
        ArgumentNullException.ThrowIfNull(visibleIds);

        var moved = new List<Channel>(movedIds.Count);
        foreach (var id in movedIds.Distinct())
        {
            var channel = FindChannel(id);
            if (channel is null)
            {
                return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
            }

            if (channel.IsSample)
            {
                return ChannelSaveResult.Fail(ChannelValidationError.SampleLocked);
            }

            moved.Add(channel);
        }

        if (moved.Count == 0)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        if (!ChannelRanking.MoveToSlot(_library, visibleIds, movedIds, slot))
        {
            return ChannelSaveResult.Success(moved[0]);
        }

        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(moved[0]);
    }

    /// <summary>Moves several real channels to one category with a single snapshot save.</summary>
    public ChannelSaveResult ChangeCategoryMany(IReadOnlyCollection<Guid> ids, string? categoryId)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (!IsKnownCategory(categoryId))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.CategoryNotFound);
        }

        var channels = ResolveModifiable(ids);
        if (channels.Count == 0)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var changed = false;
        foreach (var channel in channels)
        {
            if (!string.Equals(channel.CategoryId, categoryId, StringComparison.Ordinal))
            {
                channel.CategoryId = categoryId;
                changed = true;
            }
        }

        if (!changed)
        {
            return ChannelSaveResult.Success(channels[0]);
        }

        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(channels[0]);
    }

    /// <summary>Sets the favorite flag on several real channels with a single snapshot save.</summary>
    public ChannelSaveResult SetFavoriteMany(IReadOnlyCollection<Guid> ids, bool isFavorite)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var channels = ResolveModifiable(ids);
        if (channels.Count == 0)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var changed = false;
        foreach (var channel in channels)
        {
            if (channel.IsFavorite != isFavorite)
            {
                channel.IsFavorite = isFavorite;
                changed = true;
            }
        }

        if (!changed)
        {
            return ChannelSaveResult.Success(channels[0]);
        }

        QueueSnapshotSave();
        Changed?.Invoke(this, EventArgs.Empty);
        return ChannelSaveResult.Success(channels[0]);
    }

    /// <summary>
    /// Deletes several real channels at once. The library is replaced in one reset notification, so
    /// one snapshot save covers the whole operation; cached avatars are removed afterwards only
    /// when the final state no longer references them.
    /// </summary>
    public async Task<ChannelSaveResult> DeleteManyAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (_persistence.IsWriteBlocked)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        var channels = ResolveModifiable(ids);
        if (channels.Count == 0)
        {
            return ChannelSaveResult.Fail(ChannelValidationError.NotFound);
        }

        var removedIds = channels.Select(channel => channel.Id).ToHashSet();
        var thumbnails = channels
            .Select(channel => channel.ThumbnailPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var remaining = _library
            .Where(channel => !removedIds.Contains(channel.Id))
            .ToList();
        _library.Replace(remaining);
        if (!await FlushAndReportAsync(cancellationToken).ConfigureAwait(true))
        {
            return ChannelSaveResult.Fail(ChannelValidationError.SaveFailed);
        }

        foreach (var thumbnail in thumbnails)
        {
            DeleteAvatarIfUnreferenced(thumbnail);
        }

        return ChannelSaveResult.Success(channels[0]);
    }

    private List<Channel> ResolveModifiable(IReadOnlyCollection<Guid> ids)
    {
        var result = new List<Channel>(ids.Count);
        foreach (var id in ids.Distinct())
        {
            var channel = FindChannel(id);
            if (channel is null || channel.IsSample)
            {
                continue;
            }

            result.Add(channel);
        }

        return result;
    }

    /// <summary>Waits for every queued channel write.</summary>
    public Task FlushAsync(CancellationToken cancellationToken = default) =>
        _persistence.FlushAsync(cancellationToken);

    private ChannelDraft Normalize(ChannelDraft draft) => new()
    {
        Name = draft.Name?.Trim() ?? string.Empty,
        Url = draft.Url?.Trim() ?? string.Empty,
        Handle = draft.Handle,
        Description = TrimToNull(draft.Description),
        Notes = TrimToNull(draft.Notes),
        CategoryId = string.IsNullOrWhiteSpace(draft.CategoryId) ? null : draft.CategoryId.Trim(),
        AvatarSourcePath = string.IsNullOrWhiteSpace(draft.AvatarSourcePath) ? null : draft.AvatarSourcePath,
        RemoveAvatar = draft.RemoveAvatar,
    };

    private static ChannelValidationError ValidateBasics(ChannelDraft draft)
    {
        if (draft.Name.Length == 0)
        {
            return ChannelValidationError.NameRequired;
        }

        if (draft.Name.Length > MaxNameLength)
        {
            return ChannelValidationError.NameTooLong;
        }

        if (draft.Url.Length == 0)
        {
            return ChannelValidationError.UrlRequired;
        }

        if (!string.IsNullOrWhiteSpace(draft.Handle) &&
            !YouTubeUrlParser.IsValidHandle(draft.Handle))
        {
            return ChannelValidationError.InvalidHandle;
        }

        return ChannelValidationError.None;
    }

    private bool IsKnownCategory(string? categoryId) =>
        categoryId is null || _catalog.Contains(categoryId);

    private Channel? FindDuplicate(
        YouTubeChannelReference reference,
        string? resolvedChannelId,
        Guid? excludeId)
    {
        foreach (var existing in _library)
        {
            if (existing.IsSample || existing.Id == excludeId)
            {
                continue;
            }

            if (resolvedChannelId is not null &&
                string.Equals(existing.ChannelId, resolvedChannelId, StringComparison.Ordinal))
            {
                return existing;
            }

            if (reference.ChannelId is not null &&
                string.Equals(existing.ChannelId, reference.ChannelId, StringComparison.Ordinal))
            {
                return existing;
            }

            if (string.Equals(CurrentIdentity(existing), reference.NormalizedUrl, StringComparison.Ordinal))
            {
                return existing;
            }
        }

        return null;
    }

    private static string CurrentIdentity(Channel channel)
    {
        if (!string.IsNullOrWhiteSpace(channel.ChannelId))
        {
            return channel.ChannelId.Trim();
        }

        var parsed = YouTubeUrlParser.Parse(channel.Url);
        return parsed.IsSuccess
            ? parsed.Channel!.NormalizedUrl
            : channel.Url.Trim().TrimEnd('/').ToLowerInvariant();
    }

    /// <summary>
    /// Lists the existing, non-empty values that fresh metadata would replace with a different
    /// non-empty value. Empty current values are fills, not overwrites, so they never prompt.
    /// </summary>
    private static IReadOnlyList<ChannelRefreshFieldChange> ComputeChanges(
        Channel channel,
        ChannelMetadata metadata)
    {
        var changes = new List<ChannelRefreshFieldChange>(4);
        AddChange(changes, ChannelRefreshField.Name, channel.Name, metadata.Name);
        AddChange(changes, ChannelRefreshField.Description, channel.Description, metadata.Description);
        AddChange(changes, ChannelRefreshField.Handle, channel.Handle, metadata.Handle);
        AddChange(changes, ChannelRefreshField.ChannelId, channel.ChannelId, metadata.ChannelId);
        return changes;
    }

    private static void AddChange(
        List<ChannelRefreshFieldChange> changes,
        ChannelRefreshField field,
        string? currentValue,
        string? newValue)
    {
        if (string.IsNullOrWhiteSpace(currentValue) ||
            string.IsNullOrWhiteSpace(newValue) ||
            string.Equals(currentValue, newValue, StringComparison.Ordinal))
        {
            return;
        }

        changes.Add(new ChannelRefreshFieldChange(field, currentValue, newValue));
    }

    /// <summary>
    /// Copies API values onto a channel. The channel ID and metadata always come from the API. On
    /// create only empty user fields are filled; on an explicit refresh the live name, description
    /// and handle replace the previous values. An avatar is only replaced when it was downloaded
    /// automatically (or absent).
    /// </summary>
    /// <returns>
    /// <c>true</c> when every piece of metadata was available (and, when applicable, the avatar was
    /// downloaded); <c>false</c> when the result is partial.
    /// </returns>
    private async Task<bool> ApplyMetadataAsync(
        Channel channel,
        ChannelMetadata metadata,
        bool overwriteUserValues,
        CancellationToken cancellationToken)
    {
        var hasName = !string.IsNullOrWhiteSpace(metadata.Name);
        var hasChannelId = !string.IsNullOrWhiteSpace(metadata.ChannelId);
        var hasDescription = !string.IsNullOrWhiteSpace(metadata.Description);
        var hasHandle = !string.IsNullOrWhiteSpace(metadata.Handle);

        if (hasChannelId)
        {
            channel.ChannelId = metadata.ChannelId;
        }

        if (overwriteUserValues)
        {
            if (hasName)
            {
                channel.Name = metadata.Name!;
            }

            if (hasHandle)
            {
                channel.Handle = metadata.Handle;
            }

            if (hasDescription)
            {
                channel.Description = metadata.Description;
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(channel.Name) && hasName)
            {
                channel.Name = metadata.Name!;
            }

            if (string.IsNullOrWhiteSpace(channel.Handle) && hasHandle)
            {
                channel.Handle = metadata.Handle;
            }

            if (string.IsNullOrWhiteSpace(channel.Description) && hasDescription)
            {
                channel.Description = metadata.Description;
            }
        }

        channel.Metadata = metadata;

        var avatarAvailable = !string.IsNullOrWhiteSpace(channel.ThumbnailPath);

        if (_avatarDownloader is not null &&
            !string.IsNullOrWhiteSpace(metadata.AvatarUrl) &&
            (string.IsNullOrWhiteSpace(channel.ThumbnailPath) || channel.IsAvatarAutomatic))
        {
            var download = await _avatarDownloader
                .DownloadAsync(metadata.AvatarUrl, cancellationToken)
                .ConfigureAwait(true);

            if (download.IsSuccess && !string.IsNullOrWhiteSpace(download.RelativePath))
            {
                channel.ThumbnailPath = download.RelativePath;
                channel.IsAvatarAutomatic = true;
                avatarAvailable = true;
            }
            else
            {
                // The refresh was attempted but the new image could not be stored. Even when an old
                // automatic avatar is kept, the result is partial because the avatar is stale.
                avatarAvailable = false;
            }
        }

        return hasName && hasChannelId && hasDescription && avatarAvailable;
    }

    /// <summary>Deletes a cached avatar only when no channel in the final state references it.</summary>
    private void DeleteAvatarIfUnreferenced(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (_library.Any(channel =>
                !string.IsNullOrWhiteSpace(channel.ThumbnailPath) &&
                string.Equals(channel.ThumbnailPath, relativePath, comparison)))
        {
            return;
        }

        _avatars.Delete(relativePath);
    }

    private int NextSortOrder() => ChannelRanking.NextRank(_library);

    /// <summary>Waits for the snapshot and reports whether the newest state reached the disk.</summary>
    private async Task<bool> FlushAndReportAsync(CancellationToken cancellationToken)
    {
        await _persistence.FlushAsync(cancellationToken).ConfigureAwait(true);
        return !_persistence.HasUnsavedChanges && _persistence.LastError is null;
    }

    /// <summary>
    /// Queues a snapshot from a synchronous command. The queue records any failure for the
    /// unsaved-changes banner instead of throwing into the UI thread.
    /// </summary>
    private void QueueSnapshotSave()
    {
        _ = _persistence.SaveSnapshotAsync();
    }

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ChannelValidationError MapUrlError(YouTubeUrlError error) => error switch
    {
        YouTubeUrlError.Empty => ChannelValidationError.UrlRequired,
        YouTubeUrlError.NotYouTube => ChannelValidationError.UrlNotYouTube,
        YouTubeUrlError.UnsupportedScheme => ChannelValidationError.UrlUnsupportedScheme,
        YouTubeUrlError.Malformed => ChannelValidationError.UrlMalformed,
        YouTubeUrlError.ShortLink => ChannelValidationError.UrlShortLink,
        YouTubeUrlError.Video => ChannelValidationError.UrlVideo,
        YouTubeUrlError.Playlist => ChannelValidationError.UrlPlaylist,
        YouTubeUrlError.InvalidHandle => ChannelValidationError.UrlInvalidHandle,
        YouTubeUrlError.InvalidChannelId => ChannelValidationError.UrlInvalidChannelId,
        YouTubeUrlError.InvalidUserName => ChannelValidationError.UrlInvalidUserName,
        _ => ChannelValidationError.UrlUnsupported,
    };

    private static ChannelValidationError MapAvatarError(AvatarImportError error) => error switch
    {
        AvatarImportError.SourceMissing => ChannelValidationError.AvatarMissing,
        AvatarImportError.NotAnImage => ChannelValidationError.AvatarNotAnImage,
        AvatarImportError.TooLarge => ChannelValidationError.AvatarTooLarge,
        _ => ChannelValidationError.AvatarCopyFailed,
    };
}
