using TubeNest.Persistence;

namespace TubeNest.Services.Library;

/// <summary>One automatic pre-import backup file.</summary>
public sealed record LibraryBackupInfo(string Path, string FileName, DateTimeOffset CreatedAt, long SizeBytes);

/// <summary>
/// Creates a normal library ZIP in <c>&lt;data folder&gt;/backups</c> before an import and keeps
/// only the most recent <see cref="RetentionCount"/> files. Backups use the public export format,
/// so they can be restored through the ordinary import flow.
/// </summary>
public sealed class LibraryBackupService
{
    /// <summary>Number of automatic backups kept. Older files are deleted after a new one succeeds.</summary>
    public const int RetentionCount = 5;

    private readonly PersistencePaths _paths;
    private readonly LibraryArchiveExporter _exporter;

    public LibraryBackupService(PersistencePaths paths, LibraryArchiveExporter exporter)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        MigrateLegacyBackups();
    }

    public string BackupDirectory => _paths.BackupsDirectory;

    /// <summary>
    /// Moves automatic backups left by builds that used <c>backup</c> into the canonical
    /// <c>backups</c> folder. The old folder is never removed, and a name collision gets a unique
    /// suffix instead of overwriting either copy.
    /// </summary>
    private void MigrateLegacyBackups()
    {
        var legacyDirectory = Path.Combine(_paths.DataDirectory, PersistencePaths.LegacyBackupsFolderName);
        if (!Directory.Exists(legacyDirectory))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(BackupDirectory);

            foreach (var source in Directory.EnumerateFiles(
                         legacyDirectory,
                         LibraryArchiveFormat.BackupFileNamePrefix + "-*" + LibraryArchiveFormat.Extension,
                         SearchOption.TopDirectoryOnly))
            {
                var destination = Path.Combine(BackupDirectory, Path.GetFileName(source));
                if (File.Exists(destination))
                {
                    var extension = Path.GetExtension(source);
                    var stem = Path.GetFileNameWithoutExtension(source);
                    destination = Path.Combine(
                        BackupDirectory,
                        stem + "-legacy-" + Guid.NewGuid().ToString("N")[..8] + extension);
                }

                try
                {
                    File.Move(source, destination, overwrite: false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Keep the source in place; the next startup or List call can retry.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Migration is best effort. A future backup or listing can still succeed later.
        }
    }

    public async Task<LibraryBackupInfo> CreateAsync(
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(BackupDirectory);

        var now = DateTimeOffset.UtcNow;
        var fileName =
            $"{LibraryArchiveFormat.BackupFileNamePrefix}-{now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}" +
            LibraryArchiveFormat.Extension;
        var path = Path.Combine(BackupDirectory, fileName);

        await _exporter.ExportAsync(path, progress, cancellationToken).ConfigureAwait(false);
        Prune();

        var info = new FileInfo(path);
        return new LibraryBackupInfo(path, fileName, now, info.Exists ? info.Length : 0);
    }

    /// <summary>Backups, newest first.</summary>
    public IReadOnlyList<LibraryBackupInfo> List()
    {
        if (!Directory.Exists(BackupDirectory))
        {
            return Array.Empty<LibraryBackupInfo>();
        }

        try
        {
            return Directory
                .EnumerateFiles(BackupDirectory, "*" + LibraryArchiveFormat.Extension, SearchOption.TopDirectoryOnly)
                .Select(path =>
                {
                    var info = new FileInfo(path);
                    return new LibraryBackupInfo(
                        path,
                        info.Name,
                        info.LastWriteTimeUtc,
                        info.Length);
                })
                .OrderByDescending(backup => backup.CreatedAt)
                .ThenByDescending(backup => backup.FileName, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<LibraryBackupInfo>();
        }
    }

    /// <summary>Deletes everything beyond the newest <see cref="RetentionCount"/> files.</summary>
    public void Prune()
    {
        var backups = List();
        foreach (var backup in backups.Skip(RetentionCount))
        {
            try
            {
                File.Delete(backup.Path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
