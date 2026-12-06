using System.IO.Compression;
using System.Text.Json;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Services.Library;

/// <summary>What one export produced, including the number of avatars that could not be found.</summary>
public sealed record LibraryExportResult(
    string Path,
    int Channels,
    int Categories,
    int CustomCategories,
    int Avatars,
    int MissingAvatars);

/// <summary>
/// Writes a portable library archive. The ZIP is built in a temporary file beside the destination
/// and moved into place only when it is complete, so a failed or cancelled export never leaves a
/// partial file. Secrets are never read and development sample channels are never included.
/// </summary>
public sealed class LibraryArchiveExporter
{
    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly AvatarCache _avatars;
    private readonly ISettingsService _settings;

    public LibraryArchiveExporter(
        ChannelLibrary library,
        CategoryCatalog catalog,
        AvatarCache avatars,
        ISettingsService settings)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _avatars = avatars ?? throw new ArgumentNullException(nameof(avatars));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<LibraryExportResult> ExportAsync(
        string destinationPath,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var channels = _library
            .Where(channel => !channel.IsSample)
            .Select(ChannelCopy.Clone)
            .ToList();
        var categories = _catalog.Categories.ToList();

        var avatarPlan = BuildAvatarPlan(channels);
        var missingAvatars = channels.Count - avatarPlan.Count;

        var total = 4 + avatarPlan.Count;
        var completed = 0;
        var temporaryPath = $"{fullPath}.tmp-{Guid.NewGuid():N}";

        progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Preparing, 0, total));

        try
        {
            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81920,
                             useAsync: true))
            {
                // Keep the stream open so it can be flushed to the device after the archive has
                // written its central directory. Without that, a crash or power loss can leave a
                // truncated ZIP that the move would otherwise publish as complete.
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    WriteJson(archive, LibraryArchiveFormat.ChannelsEntry, ChannelDocument.From(channels));
                    progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Writing, ++completed, total));

                    WriteJson(archive, LibraryArchiveFormat.CategoriesEntry, CategoryDocument.From(categories));
                    progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Writing, ++completed, total));

                    WriteJson(archive, LibraryArchiveFormat.SettingsEntry, LibraryArchiveSettingsDocument.From(_settings.Current));
                    progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Writing, ++completed, total));

                    var manifest = new LibraryArchiveManifest
                    {
                        AppVersion = AppInfo.Version,
                        ExportedAt = DateTimeOffset.UtcNow,
                        ChannelCount = channels.Count,
                        CategoryCount = categories.Count,
                        CustomCategoryCount = categories.Count(category => !category.IsBuiltIn),
                        AvatarCount = avatarPlan.Count,
                    };

                    WriteJson(archive, LibraryArchiveFormat.ManifestEntry, manifest);
                    progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Writing, ++completed, total));

                    foreach (var item in avatarPlan)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var entry = archive.CreateEntry(item.EntryName, CompressionLevel.Optimal);
                        await using (var source = new FileStream(
                                         item.SourcePath,
                                         FileMode.Open,
                                         FileAccess.Read,
                                         FileShare.Read,
                                         bufferSize: 81920,
                                         useAsync: true))
                        await using (var target = entry.Open())
                        {
                            await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                        }

                        progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Writing, ++completed, total));
                    }
                }

                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, fullPath, overwrite: true);
            progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Done, total, total));

            return new LibraryExportResult(
                fullPath,
                channels.Count,
                categories.Count,
                categories.Count(category => !category.IsBuiltIn),
                avatarPlan.Count,
                missingAvatars);
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    private List<AvatarPlanItem> BuildAvatarPlan(IReadOnlyList<Channel> channels)
    {
        var plan = new List<AvatarPlanItem>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var channel in channels)
        {
            var sourcePath = _avatars.Resolve(channel.ThumbnailPath);
            if (sourcePath is null || !File.Exists(sourcePath))
            {
                channel.ThumbnailPath = null;
                channel.IsAvatarAutomatic = false;
                continue;
            }

            string extension;
            try
            {
                var info = new FileInfo(sourcePath);
                if (info.Length == 0 || info.Length > AvatarCache.MaxBytes)
                {
                    channel.ThumbnailPath = null;
                    channel.IsAvatarAutomatic = false;
                    continue;
                }

                using var stream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var header = new byte[16];
                var read = stream.Read(header, 0, header.Length);
                var detected = AvatarCache.DetectExtension(header.AsSpan(0, read));
                if (detected is null)
                {
                    channel.ThumbnailPath = null;
                    channel.IsAvatarAutomatic = false;
                    continue;
                }

                extension = detected;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                channel.ThumbnailPath = null;
                channel.IsAvatarAutomatic = false;
                continue;
            }

            string entryName;
            do
            {
                entryName = LibraryArchiveFormat.AvatarsFolder + "/" + Guid.NewGuid().ToString("N") + extension;
            }
            while (!usedNames.Add(entryName));

            plan.Add(new AvatarPlanItem(channel, sourcePath, entryName));
            channel.ThumbnailPath = entryName;
        }

        return plan;
    }

    private static void WriteJson<T>(ZipArchive archive, string entryName, T value)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var stream = entry.Open();
        JsonSerializer.Serialize(stream, value, PersistenceJson.Default);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed record AvatarPlanItem(Channel Channel, string SourcePath, string EntryName);
}
