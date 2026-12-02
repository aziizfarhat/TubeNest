using System.IO.Compression;
using System.Text.Json;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Services.Library;

/// <summary>
/// Reads and validates a library archive without touching the live library. Every check happens
/// before a package is returned: archive type, manifest and versions, entry names, entry count,
/// uncompressed size, compression ratio, duplicate names, JSON documents and avatar magic bytes.
/// </summary>
public sealed class LibraryArchiveReader
{
    /// <summary>Largest accepted number of ZIP entries.</summary>
    public const int MaxEntryCount = 4096;

    /// <summary>Largest accepted total uncompressed size (256 MB).</summary>
    public const long MaxTotalUncompressedBytes = 256L * 1024 * 1024;

    /// <summary>Largest accepted JSON document (32 MB).</summary>
    public const long MaxJsonEntryBytes = 32L * 1024 * 1024;

    /// <summary>Largest accepted avatar entry. Matches the local avatar cache limit.</summary>
    public const long MaxAvatarEntryBytes = AvatarCache.MaxBytes;

    /// <summary>Largest accepted uncompressed-to-compressed ratio for a non-trivial entry.</summary>
    public const double MaxCompressionRatio = 200;

    private const int RatioCheckThreshold = 1024 * 1024;

    public async Task<LibraryArchivePackage> ReadAsync(
        string archivePath,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);

        if (!File.Exists(archivePath))
        {
            throw new LibraryArchiveException(LibraryArchiveError.FileNotFound);
        }

        progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Reading, 0, 1));

        var stagingDirectory = Path.Combine(
            Path.GetTempPath(),
            "TubeNest",
            "Archive",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);

        try
        {
            var package = await ReadCoreAsync(archivePath, stagingDirectory, progress, cancellationToken)
                .ConfigureAwait(false);
            progress?.Report(new LibraryArchiveProgress(LibraryArchiveStage.Done, 1, 1));
            return package;
        }
        catch
        {
            TryDeleteDirectory(stagingDirectory);
            throw;
        }
    }

    private static async Task<LibraryArchivePackage> ReadCoreAsync(
        string archivePath,
        string stagingDirectory,
        IProgress<LibraryArchiveProgress>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var file = new FileStream(
                archivePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                useAsync: true);

            using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);

            var entries = ValidateEntries(archive);
            cancellationToken.ThrowIfCancellationRequested();

            var manifest = await ReadManifestAsync(entries, cancellationToken).ConfigureAwait(false);
            ValidateManifest(manifest);

            var warnings = new List<LibraryArchiveWarning>();

            var channels = await ReadChannelsAsync(entries, warnings, cancellationToken).ConfigureAwait(false);
            var categories = await ReadCategoriesAsync(entries, warnings, cancellationToken).ConfigureAwait(false);
            var settings = await ReadSettingsAsync(entries, warnings, cancellationToken).ConfigureAwait(false);
            var avatars = await ReadAvatarsAsync(entries, stagingDirectory, warnings, progress, cancellationToken)
                .ConfigureAwait(false);

            return new LibraryArchivePackage(
                manifest,
                channels,
                categories,
                settings,
                avatars,
                warnings,
                stagingDirectory);
        }
        catch (LibraryArchiveException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.NotAZip);
        }
        catch (JsonException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.IoError);
        }
    }

    private static Dictionary<string, ZipArchiveEntry> ValidateEntries(ZipArchive archive)
    {
        if (archive.Entries.Count > MaxEntryCount)
        {
            throw new LibraryArchiveException(LibraryArchiveError.TooManyEntries);
        }

        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        long total = 0;

        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName;

            if (!IsSafeEntryName(name))
            {
                throw new LibraryArchiveException(LibraryArchiveError.UnsafeEntry, name);
            }

            var isDirectory = name.EndsWith('/');
            var key = name.TrimEnd('/');

            if (isDirectory)
            {
                if (!string.Equals(key, LibraryArchiveFormat.AvatarsFolder, StringComparison.OrdinalIgnoreCase))
                {
                    throw new LibraryArchiveException(LibraryArchiveError.UnknownEntry, name);
                }

                continue;
            }

            if (!entries.TryAdd(key, entry))
            {
                throw new LibraryArchiveException(LibraryArchiveError.DuplicateEntry, name);
            }

            if (!IsKnownEntry(key) && !IsAvatarEntry(key) && !IsSecretsEntry(key))
            {
                throw new LibraryArchiveException(LibraryArchiveError.UnknownEntry, name);
            }

            long length;
            try
            {
                length = entry.Length;
            }
            catch (InvalidDataException)
            {
                throw new LibraryArchiveException(LibraryArchiveError.NotAZip, name);
            }

            total += length;
            if (total > MaxTotalUncompressedBytes)
            {
                throw new LibraryArchiveException(LibraryArchiveError.ArchiveTooLarge, name);
            }

            if (IsAvatarEntry(key) && length > MaxAvatarEntryBytes)
            {
                throw new LibraryArchiveException(LibraryArchiveError.ArchiveTooLarge, name);
            }

            if (!IsAvatarEntry(key) && length > MaxJsonEntryBytes)
            {
                throw new LibraryArchiveException(LibraryArchiveError.ArchiveTooLarge, name);
            }

            if (length > RatioCheckThreshold &&
                entry.CompressedLength > 0 &&
                (double)length / entry.CompressedLength > MaxCompressionRatio)
            {
                throw new LibraryArchiveException(LibraryArchiveError.CompressionRatioExceeded, name);
            }
        }

        return entries;
    }

    /// <summary>
    /// Rejects traversal, absolute paths, drive letters, backslashes and empty segments. A name is
    /// only ever used as a dictionary key, but refusing it early keeps the contract explicit.
    /// </summary>
    public static bool IsSafeEntryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 512)
        {
            return false;
        }

        if (name.Contains('\\') || name.Contains(':') || name.Contains('\0'))
        {
            return false;
        }

        if (name.Any(char.IsControl))
        {
            return false;
        }

        if (name.StartsWith('/') || Path.IsPathRooted(name))
        {
            return false;
        }

        var segments = name.Split('/');
        foreach (var segment in segments)
        {
            if (segment.Length == 0 || segment == "." || segment == "..")
            {
                // A trailing slash is the only accepted empty segment (a directory entry).
                if (segment.Length == 0 && name.EndsWith('/') && segment == segments[^1])
                {
                    continue;
                }

                return false;
            }
        }

        return true;
    }

    private static bool IsKnownEntry(string name) =>
        string.Equals(name, LibraryArchiveFormat.ManifestEntry, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, LibraryArchiveFormat.ChannelsEntry, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, LibraryArchiveFormat.CategoriesEntry, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, LibraryArchiveFormat.SettingsEntry, StringComparison.OrdinalIgnoreCase);

    private static bool IsSecretsEntry(string name) =>
        string.Equals(name, LibraryArchiveFormat.SecretsEntry, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, ".env", StringComparison.OrdinalIgnoreCase);

    private static bool IsAvatarEntry(string name)
    {
        var prefix = LibraryArchiveFormat.AvatarsFolder + "/";
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var fileName = name[prefix.Length..];
        return fileName.Length > 0 &&
               fileName.IndexOf('/') < 0 &&
               fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !fileName.Contains("..", StringComparison.Ordinal);
    }

    private static async Task<LibraryArchiveManifest> ReadManifestAsync(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        CancellationToken cancellationToken)
    {
        if (!TryGetEntry(entries, LibraryArchiveFormat.ManifestEntry, out var entry))
        {
            throw new LibraryArchiveException(LibraryArchiveError.MissingManifest);
        }

        var bytes = await ReadEntryAsync(entry!, MaxJsonEntryBytes, cancellationToken).ConfigureAwait(false);
        var manifest = JsonSerializer.Deserialize<LibraryArchiveManifest>(bytes, PersistenceJson.Default);

        return manifest ?? throw new LibraryArchiveException(LibraryArchiveError.InvalidManifest);
    }

    private static void ValidateManifest(LibraryArchiveManifest manifest)
    {
        if (!string.Equals(manifest.Format, LibraryArchiveFormat.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidManifest);
        }

        if (manifest.FormatVersion > LibraryArchiveFormat.CurrentVersion)
        {
            throw new LibraryArchiveException(LibraryArchiveError.FutureFormat);
        }

        if (manifest.FormatVersion < 1)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidManifest);
        }

        if (manifest.ChannelsSchemaVersion > ChannelStore.CurrentSchemaVersion ||
            manifest.CategoriesSchemaVersion > CategoryStore.CurrentSchemaVersion ||
            manifest.SettingsSchemaVersion > LibraryArchiveSettingsDocument.CurrentSchemaVersion)
        {
            throw new LibraryArchiveException(LibraryArchiveError.FutureFormat);
        }
    }

    private static async Task<IReadOnlyList<Channel>> ReadChannelsAsync(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        List<LibraryArchiveWarning> warnings,
        CancellationToken cancellationToken)
    {
        if (!TryGetEntry(entries, LibraryArchiveFormat.ChannelsEntry, out var entry))
        {
            throw new LibraryArchiveException(LibraryArchiveError.MissingChannels);
        }

        var bytes = await ReadEntryAsync(entry!, MaxJsonEntryBytes, cancellationToken).ConfigureAwait(false);
        var document = JsonSerializer.Deserialize<ChannelDocument>(bytes, PersistenceJson.Default);

        if (document is null)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }

        if (document.SchemaVersion > ChannelStore.CurrentSchemaVersion)
        {
            throw new LibraryArchiveException(LibraryArchiveError.FutureFormat);
        }

        var rawCount = document.Channels?.Count ?? 0;
        var channels = document.ToChannels()
            .Where(channel => !channel.IsSample)
            .ToList();

        var rejected = rawCount - channels.Count;
        if (rejected > 0)
        {
            warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.RejectedChannels, Count: rejected));
        }

        return channels;
    }

    private static async Task<CategoryDocument> ReadCategoriesAsync(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        List<LibraryArchiveWarning> warnings,
        CancellationToken cancellationToken)
    {
        if (!TryGetEntry(entries, LibraryArchiveFormat.CategoriesEntry, out var entry))
        {
            warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.MissingCategories));
            return new CategoryDocument();
        }

        var bytes = await ReadEntryAsync(entry!, MaxJsonEntryBytes, cancellationToken).ConfigureAwait(false);
        var document = JsonSerializer.Deserialize<CategoryDocument>(bytes, PersistenceJson.Default);

        if (document is null)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }

        if (document.SchemaVersion > CategoryStore.CurrentSchemaVersion)
        {
            throw new LibraryArchiveException(LibraryArchiveError.FutureFormat);
        }

        // Run the real repair path so a hand-edited archive cannot inject an invalid custom
        // category. Only the custom count is compared: built-ins always come from the app.
        var builtIns = BuiltInCategories.Create();
        var repairedCatalog = CategoryCatalogFactory.Create(builtIns, document).Catalog;
        var repairedCustomCount = repairedCatalog.Categories.Count(category => !category.IsBuiltIn);
        var rawCustomCount = document.CustomCategories?.Count ?? 0;
        if (rawCustomCount > repairedCustomCount)
        {
            warnings.Add(new LibraryArchiveWarning(
                LibraryArchiveWarningCode.RejectedCategories,
                Count: rawCustomCount - repairedCustomCount));
        }

        var customIds = new HashSet<string>(
            (document.CustomCategories ?? new List<Category>())
                .Where(category => category is not null && !string.IsNullOrWhiteSpace(category.Id))
                .Select(category => category.Id.Trim()),
            StringComparer.Ordinal);
        var builtInIds = new HashSet<string>(
            builtIns.Select(category => category.Id),
            StringComparer.Ordinal);

        foreach (var id in (document.CategoryOrder ?? new List<string>())
                     .Where(id => !string.IsNullOrWhiteSpace(id))
                     .Select(id => id.Trim())
                     .Distinct(StringComparer.Ordinal))
        {
            if (!builtInIds.Contains(id) && !customIds.Contains(id))
            {
                warnings.Add(new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.UnknownBuiltInCategory,
                    id));
            }
        }

        return document;
    }

    private static async Task<LibraryArchiveSettingsDocument?> ReadSettingsAsync(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        List<LibraryArchiveWarning> warnings,
        CancellationToken cancellationToken)
    {
        if (!TryGetEntry(entries, LibraryArchiveFormat.SettingsEntry, out var entry))
        {
            warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.MissingSettings));
            return null;
        }

        var bytes = await ReadEntryAsync(entry!, MaxJsonEntryBytes, cancellationToken).ConfigureAwait(false);
        LibraryArchiveSettingsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<LibraryArchiveSettingsDocument>(bytes, PersistenceJson.Default);
        }
        catch (JsonException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }
        catch (NotSupportedException)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }

        if (document is null)
        {
            throw new LibraryArchiveException(LibraryArchiveError.InvalidJson);
        }

        if (document.SchemaVersion > LibraryArchiveSettingsDocument.CurrentSchemaVersion)
        {
            throw new LibraryArchiveException(LibraryArchiveError.FutureFormat);
        }

        return document;
    }

    private static async Task<IReadOnlyDictionary<string, string>> ReadAvatarsAsync(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        string stagingDirectory,
        List<LibraryArchiveWarning> warnings,
        IProgress<LibraryArchiveProgress>? progress,
        CancellationToken cancellationToken)
    {
        var avatars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var avatarEntries = entries
            .Where(pair => IsAvatarEntry(pair.Key))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToList();

        var completed = 0;
        foreach (var (entryName, entry) in avatarEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            completed++;

            var bytes = await ReadEntryAsync(entry, MaxAvatarEntryBytes, cancellationToken).ConfigureAwait(false);
            var extension = AvatarCache.DetectExtension(bytes);

            if (bytes.Length == 0 || extension is null)
            {
                warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.InvalidAvatar, entryName));
                progress?.Report(new LibraryArchiveProgress(
                    LibraryArchiveStage.Validating,
                    completed,
                    avatarEntries.Count));
                continue;
            }

            var stagedName = Guid.NewGuid().ToString("N") + extension;
            var stagedPath = Path.Combine(stagingDirectory, stagedName);
            await File.WriteAllBytesAsync(stagedPath, bytes, cancellationToken).ConfigureAwait(false);
            avatars[entryName] = stagedPath;

            progress?.Report(new LibraryArchiveProgress(
                LibraryArchiveStage.Validating,
                completed,
                avatarEntries.Count));
        }

        foreach (var (entryName, _) in entries.Where(pair => IsSecretsEntry(pair.Key)))
        {
            warnings.Add(new LibraryArchiveWarning(LibraryArchiveWarningCode.CredentialsIgnored, entryName));
        }

        return avatars;
    }

    private static bool TryGetEntry(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        string name,
        out ZipArchiveEntry? entry)
    {
        if (entries.TryGetValue(name, out var found))
        {
            entry = found;
            return true;
        }

        entry = null;
        return false;
    }

    private static async Task<byte[]> ReadEntryAsync(
        ZipArchiveEntry entry,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        if (entry.Length > maxBytes)
        {
            throw new LibraryArchiveException(LibraryArchiveError.ArchiveTooLarge, entry.FullName);
        }

        using var source = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];

        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maxBytes)
            {
                throw new LibraryArchiveException(LibraryArchiveError.ArchiveTooLarge, entry.FullName);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
