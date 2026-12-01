using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Themes;

namespace TubeNest.Services.Library;

/// <summary>
/// Applies a plan through the existing stores. A complete backup is written first; categories are
/// saved before channels so every reference is valid, and any failure restores the captured
/// pre-import snapshot. The YouTube key is never read or written.
/// </summary>
public sealed class LibraryImportApplier
{
    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly IChannelStore _channelStore;
    private readonly ICategoryStore _categoryStore;
    private readonly ISettingsService _settings;
    private readonly IThemeService _theme;
    private readonly IAccentService _accent;
    private readonly AvatarCache _avatars;
    private readonly LibraryBackupService _backups;
    private readonly ChannelLibraryPersistence _channelPersistence;

    public LibraryImportApplier(
        ChannelLibrary library,
        CategoryCatalog catalog,
        IChannelStore channelStore,
        ICategoryStore categoryStore,
        ISettingsService settings,
        IThemeService theme,
        IAccentService accent,
        AvatarCache avatars,
        LibraryBackupService backups,
        ChannelLibraryPersistence channelPersistence)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _channelStore = channelStore ?? throw new ArgumentNullException(nameof(channelStore));
        _categoryStore = categoryStore ?? throw new ArgumentNullException(nameof(categoryStore));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _accent = accent ?? throw new ArgumentNullException(nameof(accent));
        _avatars = avatars ?? throw new ArgumentNullException(nameof(avatars));
        _backups = backups ?? throw new ArgumentNullException(nameof(backups));
        _channelPersistence = channelPersistence ?? throw new ArgumentNullException(nameof(channelPersistence));
    }

    public async Task<LibraryImportReport> ApplyAsync(
        LibraryArchivePackage package,
        LibraryImportPlan plan,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(plan);

        // Let any queued autosave finish so the backup and the snapshot describe the same state.
        await _channelPersistence.FlushAsync(cancellationToken).ConfigureAwait(false);
        await _settings.FlushAsync(cancellationToken).ConfigureAwait(false);

        var snapshotChannels = _library
            .Where(channel => !channel.IsSample)
            .Select(ChannelCopy.Clone)
            .ToList();
        var sampleChannels = _library
            .Where(channel => channel.IsSample)
            .Select(ChannelCopy.Clone)
            .ToList();
        var snapshotCategories = _catalog.Categories.Select(CategoryCopy.Clone).ToList();
        var snapshotSettings = _settings.Current;

        progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.BackingUp, 0, 1));

        LibraryBackupInfo backup;
        try
        {
            backup = await _backups.CreateAsync(progress, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.BackupFailed);
        }

        var copiedAvatars = new List<string>();

        try
        {
            progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Applying, 0, 1));

            await CopyAvatarsAsync(package, plan, copiedAvatars, cancellationToken).ConfigureAwait(false);

            await _categoryStore
                .SaveAsync(CategoryDocument.From(plan.FinalCategories), cancellationToken)
                .ConfigureAwait(false);
            await _channelStore
                .SaveAsync(plan.FinalChannels, cancellationToken)
                .ConfigureAwait(false);

            _settings.Update(_ => plan.FinalSettings);
            await _settings.FlushAsync(cancellationToken).ConfigureAwait(false);

            if (plan.Options.ImportAppearance)
            {
                _theme.Apply(plan.FinalSettings.Theme);
                _accent.Apply(plan.FinalSettings.AccentColor);
            }

            _catalog.Replace(plan.FinalCategories);

            var finalChannels = new List<Channel>(plan.FinalChannels.Count + sampleChannels.Count);
            finalChannels.AddRange(plan.FinalChannels);
            for (var index = 0; index < sampleChannels.Count; index++)
            {
                // Sample channels stay in memory only and never reach the archive or the store.
                sampleChannels[index].SortOrder = plan.FinalChannels.Count + index;
                finalChannels.Add(sampleChannels[index]);
            }

            _library.Replace(finalChannels);

            progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Done, 1, 1));

            return new LibraryImportReport(
                plan.Options.Mode,
                plan.ImportedChannels,
                plan.SkippedDuplicates,
                plan.ReplacedDuplicates,
                plan.ConflictingChannels,
                plan.FailedChannels,
                plan.ImportedCustomCategories,
                plan.MappedCategories,
                copiedAvatars.Count,
                Math.Max(0, plan.AvatarsSkipped + plan.AvatarEntries.Count - copiedAvatars.Count),
                plan.SkippedChannelNames,
                plan.FailedChannelNames,
                plan.Warnings,
                backup.Path);
        }
        catch (OperationCanceledException)
        {
            await RollbackAsync(
                snapshotChannels,
                snapshotCategories,
                snapshotSettings,
                sampleChannels,
                copiedAvatars).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            var restored = await RollbackAsync(
                snapshotChannels,
                snapshotCategories,
                snapshotSettings,
                sampleChannels,
                copiedAvatars).ConfigureAwait(false);

            throw new LibraryArchiveException(
                restored ? LibraryArchiveError.ApplyFailed : LibraryArchiveError.RestoreFailed)
            {
                BackupPath = backup.Path,
            };
        }
    }

    private async Task CopyAvatarsAsync(
        LibraryArchivePackage package,
        LibraryImportPlan plan,
        List<string> copiedAvatars,
        CancellationToken cancellationToken)
    {
        if (plan.AvatarEntries.Count == 0)
        {
            return;
        }

        var channelsById = plan.FinalChannels.ToDictionary(channel => channel.Id);

        foreach (var (channelId, entryName) in plan.AvatarEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!package.AvatarFiles.TryGetValue(entryName, out var stagedPath) ||
                !File.Exists(stagedPath) ||
                !channelsById.TryGetValue(channelId, out var channel))
            {
                plan.Warnings.Add(new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.MissingAvatar,
                    entryName));
                continue;
            }

            byte[] bytes;
            try
            {
                bytes = await File.ReadAllBytesAsync(stagedPath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                plan.Warnings.Add(new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.MissingAvatar,
                    entryName));
                continue;
            }

            var relativePath = _avatars.StoreImported(bytes);
            if (relativePath is null)
            {
                plan.Warnings.Add(new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.InvalidAvatar,
                    entryName));
                continue;
            }

            channel.ThumbnailPath = relativePath;
            copiedAvatars.Add(relativePath);
        }
    }

    private async Task<bool> RollbackAsync(
        IReadOnlyList<Channel> snapshotChannels,
        IReadOnlyList<Category> snapshotCategories,
        AppSettings snapshotSettings,
        IReadOnlyList<Channel> sampleChannels,
        IReadOnlyList<string> copiedAvatars)
    {
        try
        {
            foreach (var relativePath in copiedAvatars)
            {
                _avatars.Delete(relativePath);
            }

            await _categoryStore
                .SaveAsync(CategoryDocument.From(snapshotCategories), CancellationToken.None)
                .ConfigureAwait(false);
            await _channelStore
                .SaveAsync(snapshotChannels, CancellationToken.None)
                .ConfigureAwait(false);

            _settings.Update(_ => snapshotSettings);
            await _settings.FlushAsync(CancellationToken.None).ConfigureAwait(false);

            _theme.Apply(snapshotSettings.Theme);
            _accent.Apply(snapshotSettings.AccentColor);

            _catalog.Replace(snapshotCategories);

            var restored = new List<Channel>(snapshotChannels.Count + sampleChannels.Count);
            restored.AddRange(snapshotChannels);
            for (var index = 0; index < sampleChannels.Count; index++)
            {
                sampleChannels[index].SortOrder = snapshotChannels.Count + index;
                restored.Add(sampleChannels[index]);
            }

            _library.Replace(restored);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }
}
