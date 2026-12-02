using TubeNest.Infrastructure;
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
/// <remarks>
/// Disk I/O runs off the UI thread, but every change to the in-memory library, catalog, settings
/// and live appearance goes through <see cref="IUiDispatcher"/>. Before this, an import that
/// resumed on a worker thread mutated Avalonia-bound collections and theme resources from the
/// wrong thread, which could close the application or force a failed rollback.
/// </remarks>
public sealed class LibraryImportApplier
{
    private const int RestoreAttempts = 3;

    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly IChannelStore _channelStore;
    private readonly ICategoryStore _categoryStore;
    private readonly ISettingsService _settings;
    private readonly ISettingsStore _settingsStore;
    private readonly IThemeService _theme;
    private readonly IAccentService _accent;
    private readonly AvatarCache _avatars;
    private readonly LibraryBackupService _backups;
    private readonly ChannelLibraryPersistence _channelPersistence;
    private readonly IUiDispatcher _dispatcher;
    private readonly PersistencePaths _paths;

    public LibraryImportApplier(
        ChannelLibrary library,
        CategoryCatalog catalog,
        IChannelStore channelStore,
        ICategoryStore categoryStore,
        ISettingsService settings,
        ISettingsStore settingsStore,
        IThemeService theme,
        IAccentService accent,
        AvatarCache avatars,
        LibraryBackupService backups,
        ChannelLibraryPersistence channelPersistence,
        IUiDispatcher dispatcher,
        PersistencePaths paths)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _channelStore = channelStore ?? throw new ArgumentNullException(nameof(channelStore));
        _categoryStore = categoryStore ?? throw new ArgumentNullException(nameof(categoryStore));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
        _accent = accent ?? throw new ArgumentNullException(nameof(accent));
        _avatars = avatars ?? throw new ArgumentNullException(nameof(avatars));
        _backups = backups ?? throw new ArgumentNullException(nameof(backups));
        _channelPersistence = channelPersistence ?? throw new ArgumentNullException(nameof(channelPersistence));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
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

        ImportSnapshot snapshot = null!;
        await _dispatcher
            .InvokeAsync(() => snapshot = CaptureSnapshot())
            .ConfigureAwait(false);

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

            // Write the settings through the store directly: SettingsService.Update only queues a
            // background save and swallows failures, which would hide a real settings error.
            await _settingsStore
                .SaveAsync(plan.FinalSettings, cancellationToken)
                .ConfigureAwait(false);

            // Everything from here on is in-memory or live UI state. It must run on the UI thread.
            await _dispatcher.InvokeAsync(() =>
            {
                _settings.Update(_ => plan.FinalSettings);
                _catalog.Replace(plan.FinalCategories);
                _library.Replace(BuildFinalChannels(plan.FinalChannels, snapshot.SampleChannels));
            }).ConfigureAwait(false);

            // Appearance is live UI state too. Failing to restyle the window must not undo a
            // successfully written library, so it is reported as a warning instead of a rollback.
            if (plan.Options.ImportAppearance)
            {
                await ApplyAppearanceAsync(plan.FinalSettings, plan.Warnings).ConfigureAwait(false);
            }

            // The direct write above is authoritative; this only waits for the queued copy so no
            // write is still running when the report is shown or the application exits.
            await _settings.FlushAsync(cancellationToken).ConfigureAwait(false);

            // Replace/restore drops references to the previous library's avatars. Sweep the files
            // that are now unused, off the UI thread and only after everything was persisted.
            // Sample channels are included as references so their files are never removed.
            var finalChannels = plan.FinalChannels.Concat(snapshot.SampleChannels).ToList();
            await Task.Run(
                () => AvatarMaintenance.SweepAfterImport(_avatars, finalChannels),
                CancellationToken.None).ConfigureAwait(false);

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
            await RollbackAsync(snapshot, copiedAvatars).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            // Keep the real cause in the diagnostic log before the archive error replaces it.
            AppLog.Error("library-import", exception);

            var restored = await RollbackAsync(snapshot, copiedAvatars).ConfigureAwait(false);

            throw new LibraryArchiveException(
                restored ? LibraryArchiveError.ApplyFailed : LibraryArchiveError.RestoreFailed)
            {
                BackupPath = backup.Path,
            };
        }
    }

    private ImportSnapshot CaptureSnapshot()
    {
        var channels = _library
            .Where(channel => !channel.IsSample)
            .Select(ChannelCopy.Clone)
            .ToList();
        var sampleChannels = _library
            .Where(channel => channel.IsSample)
            .Select(ChannelCopy.Clone)
            .ToList();
        var categories = _catalog.Categories.Select(CategoryCopy.Clone).ToList();

        return new ImportSnapshot(channels, sampleChannels, categories, _settings.Current);
    }

    /// <summary>Updates live appearance, turning a failure into a report warning.</summary>
    private async Task ApplyAppearanceAsync(AppSettings settings, List<LibraryArchiveWarning> warnings)
    {
        try
        {
            await _dispatcher.InvokeAsync(() =>
            {
                _theme.Apply(settings.Theme);
                _accent.Apply(settings.AccentColor);
            }).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            AppLog.Error("library-appearance", exception);
            warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.AppearanceNotApplied));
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

    /// <summary>
    /// Restores the captured snapshot. The file writes deliberately use fresh stores built from
    /// <see cref="PersistencePaths"/>: if the store that failed during apply was the broken part,
    /// reusing it would make the restore fail for the same reason. Each write is retried briefly
    /// to survive a transient lock or a file still being finalized.
    /// </summary>
    private async Task<bool> RollbackAsync(ImportSnapshot snapshot, IReadOnlyList<string> copiedAvatars)
    {
        var restored = true;

        foreach (var relativePath in copiedAvatars)
        {
            try
            {
                _avatars.Delete(relativePath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                AppLog.Error("library-restore-avatar", exception);
                restored = false;
            }
        }

        restored &= await TryRestoreFileAsync(
            "categories",
            () => new CategoryStore(_paths.CategoriesFile)
                .SaveAsync(CategoryDocument.From(snapshot.Categories), CancellationToken.None))
            .ConfigureAwait(false);
        restored &= await TryRestoreFileAsync(
            "channels",
            () => new ChannelStore(_paths.ChannelsFile)
                .SaveAsync(snapshot.Channels, CancellationToken.None))
            .ConfigureAwait(false);
        restored &= await TryRestoreFileAsync(
            "settings",
            () => new SettingsStore(_paths.SettingsFile)
                .SaveAsync(snapshot.Settings, CancellationToken.None))
            .ConfigureAwait(false);

        try
        {
            await _dispatcher.InvokeAsync(() =>
            {
                _settings.Update(_ => snapshot.Settings);
                _catalog.Replace(snapshot.Categories);
                _library.Replace(BuildFinalChannels(snapshot.Channels, snapshot.SampleChannels));
                _theme.Apply(snapshot.Settings.Theme);
                _accent.Apply(snapshot.Settings.AccentColor);
            }).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            AppLog.Error("library-restore-ui", exception);
            restored = false;
        }

        return restored;
    }

    private static async Task<bool> TryRestoreFileAsync(string label, Func<Task> write)
    {
        for (var attempt = 1; attempt <= RestoreAttempts; attempt++)
        {
            try
            {
                await write().ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException or ArgumentException)
            {
                if (attempt == RestoreAttempts)
                {
                    AppLog.Error("library-restore-" + label, exception);
                    return false;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt)).ConfigureAwait(false);
            }
        }

        return false;
    }

    private static List<Channel> BuildFinalChannels(
        IReadOnlyList<Channel> channels,
        IReadOnlyList<Channel> sampleChannels)
    {
        var result = new List<Channel>(channels.Count + sampleChannels.Count);
        result.AddRange(channels);

        for (var index = 0; index < sampleChannels.Count; index++)
        {
            // Sample channels stay in memory only and never reach the archive or the store.
            sampleChannels[index].SortOrder = channels.Count + index;
            result.Add(sampleChannels[index]);
        }

        return result;
    }

    private sealed record ImportSnapshot(
        IReadOnlyList<Channel> Channels,
        IReadOnlyList<Channel> SampleChannels,
        IReadOnlyList<Category> Categories,
        AppSettings Settings);
}
