using TubeNest.Infrastructure;

namespace TubeNest.Services.Channels;

/// <summary>Outcome of an orphan sweep: how many files were removed and how many bytes freed.</summary>
public readonly record struct AvatarSweepResult(int DeletedCount, long BytesFreed)
{
    public static AvatarSweepResult Empty => new(0, 0);
}

/// <summary>Reason a local avatar could not be imported. Mapped to a localized message by the UI.</summary>
public enum AvatarImportError
{
    None,
    SourceMissing,
    NotAnImage,
    TooLarge,
    CopyFailed,
}

/// <summary>Outcome of <see cref="AvatarCache.ImportAsync"/>.</summary>
public readonly record struct AvatarImportResult(
    bool IsSuccess,
    string? RelativePath,
    AvatarImportError Error)
{
    public static AvatarImportResult Success(string relativePath) =>
        new(true, relativePath, AvatarImportError.None);

    public static AvatarImportResult Fail(AvatarImportError error) => new(false, null, error);
}

/// <summary>Reason a remote avatar could not be downloaded. Mapped to a localized message by the UI.</summary>
public enum AvatarDownloadError
{
    None,
    InvalidUrl,
    NotHttps,
    DownloadFailed,
    NotAnImage,
    TooLarge,
    Timeout,
}

/// <summary>Outcome of <see cref="AvatarCache.DownloadAsync"/>.</summary>
public readonly record struct AvatarDownloadResult(
    bool IsSuccess,
    string? RelativePath,
    AvatarDownloadError Error)
{
    public static AvatarDownloadResult Success(string relativePath) =>
        new(true, relativePath, AvatarDownloadError.None);

    public static AvatarDownloadResult Fail(AvatarDownloadError error) => new(false, null, error);
}

/// <summary>
/// Owns the local avatar files. Selected images are validated by their magic bytes, copied into a
/// dedicated <c>avatars</c> folder under a generated name, and referenced by a path relative to the
/// data directory. User file names are never reused, so a crafted name cannot escape the folder or
/// overwrite another file.
/// </summary>
public sealed class AvatarCache
{
    public const string FolderName = "avatars";

    /// <summary>Largest accepted source image (5 MB).</summary>
    public const long MaxBytes = 5 * 1024 * 1024;

    /// <summary>Per-download timeout for remote avatars.</summary>
    public static TimeSpan DownloadTimeout => TimeSpan.FromSeconds(15);

    private const int HeaderLength = 16;

    private static readonly byte[] PngSignature =
        { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static readonly byte[] Gif87 = { 0x47, 0x49, 0x46, 0x38, 0x37, 0x61 };
    private static readonly byte[] Gif89 = { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 };
    private static readonly byte[] Riff = { 0x52, 0x49, 0x46, 0x46 };
    private static readonly byte[] Webp = { 0x57, 0x45, 0x42, 0x50 };

    private readonly string _dataDirectory;

    public AvatarCache(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        _dataDirectory = Path.GetFullPath(dataDirectory);
        AvatarDirectory = Path.Combine(_dataDirectory, FolderName);
    }

    /// <summary>Absolute path of the avatar folder.</summary>
    public string AvatarDirectory { get; }

    /// <summary>Copies and validates a local image, returning its path relative to the data folder.</summary>
    public async Task<AvatarImportResult> ImportAsync(
        string? sourcePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return AvatarImportResult.Fail(AvatarImportError.SourceMissing);
        }

        string extension;
        try
        {
            var info = new FileInfo(sourcePath);
            if (info.Length == 0)
            {
                return AvatarImportResult.Fail(AvatarImportError.NotAnImage);
            }

            if (info.Length > MaxBytes)
            {
                return AvatarImportResult.Fail(AvatarImportError.TooLarge);
            }

            var detected = await DetectExtensionAsync(sourcePath, cancellationToken).ConfigureAwait(false);
            if (detected is null)
            {
                return AvatarImportResult.Fail(AvatarImportError.NotAnImage);
            }

            extension = detected;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return AvatarImportResult.Fail(AvatarImportError.CopyFailed);
        }

        var fileName = Guid.NewGuid().ToString("N") + extension;
        var destination = Path.Combine(AvatarDirectory, fileName);

        try
        {
            Directory.CreateDirectory(AvatarDirectory);

            await using (var source = new FileStream(
                             sourcePath,
                             FileMode.Open,
                             FileAccess.Read,
                             FileShare.Read,
                             bufferSize: 81920,
                             useAsync: true))
            await using (var target = new FileStream(
                             destination,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81920,
                             useAsync: true))
            {
                await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }

            if (new FileInfo(destination).Length > MaxBytes)
            {
                TryDelete(destination);
                return AvatarImportResult.Fail(AvatarImportError.TooLarge);
            }
        }
        catch (OperationCanceledException)
        {
            TryDelete(destination);
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDelete(destination);
            return AvatarImportResult.Fail(AvatarImportError.CopyFailed);
        }

        return AvatarImportResult.Success(FolderName + "/" + fileName);
    }

    /// <summary>Absolute path for a stored relative avatar path, or <c>null</c> when it is unsafe.</summary>
    public string? Resolve(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var normalized = relativePath
            .Trim()
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(normalized) ||
            normalized.Split(Path.DirectorySeparatorChar).Any(part => part == ".."))
        {
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(Path.Combine(_dataDirectory, normalized));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        var avatarRoot = Path.GetFullPath(AvatarDirectory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        // Only files directly inside the avatar folder are valid. This rejects both traversal
        // and a relative path that points at channels.json or another data file.
        if (!string.Equals(Path.GetDirectoryName(fullPath), avatarRoot, comparison) ||
            !fullPath.StartsWith(avatarRoot + Path.DirectorySeparatorChar, comparison))
        {
            return null;
        }

        return fullPath;
    }

    /// <summary>Best-effort removal of a cached avatar. Never throws at the caller.</summary>
    public void Delete(string? relativePath)
    {
        var path = Resolve(relativePath);
        if (path is not null)
        {
            TryDelete(path);
        }
    }

    /// <summary>How recently modified a file must be to be left alone by an orphan sweep.</summary>
    public static TimeSpan SweepMinimumAge => TimeSpan.FromMinutes(5);

    /// <summary>
    /// Removes regular files directly inside the avatar folder that no supplied relative path
    /// references. Only the top directory is scanned, links/reparse points are skipped, and files
    /// modified after <paramref name="modifiedBeforeUtc"/> are kept so an in-progress write is never
    /// interrupted. Best effort: failures are ignored and summarized in one log line.
    /// </summary>
    public AvatarSweepResult SweepOrphans(
        IEnumerable<string?> referencedPaths,
        DateTimeOffset? modifiedBeforeUtc = null)
    {
        ArgumentNullException.ThrowIfNull(referencedPaths);

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        var referenced = new HashSet<string>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var relativePath in referencedPaths)
        {
            var absolute = Resolve(relativePath);
            if (absolute is not null)
            {
                referenced.Add(absolute);
            }
        }

        var cutoff = modifiedBeforeUtc ?? DateTimeOffset.UtcNow - SweepMinimumAge;
        var deleted = 0;
        long bytesFreed = 0;

        try
        {
            if (!Directory.Exists(AvatarDirectory))
            {
                return AvatarSweepResult.Empty;
            }

            var root = Path.GetFullPath(AvatarDirectory);
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly))
            {
                string fullPath;
                FileInfo info;
                try
                {
                    fullPath = Path.GetFullPath(file);
                    if (!string.Equals(Path.GetDirectoryName(fullPath), root, comparison))
                    {
                        continue;
                    }

                    info = new FileInfo(fullPath);
                    if (!info.Exists ||
                        info.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                        info.LastWriteTimeUtc > cutoff.UtcDateTime ||
                        referenced.Contains(fullPath))
                    {
                        continue;
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    continue;
                }

                var length = info.Length;
                try
                {
                    info.Delete();
                    deleted++;
                    bytesFreed += length;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    // A locked file is retried on the next sweep; it is not an application failure.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new AvatarSweepResult(deleted, bytesFreed);
        }

        if (deleted > 0)
        {
            AppLog.Write(
                "avatar-sweep",
                $"Removed {deleted} orphaned avatar file(s), freed {bytesFreed} byte(s).");
        }

        return new AvatarSweepResult(deleted, bytesFreed);
    }

    /// <summary>
    /// Finds an existing cached file whose name starts with <paramref name="stem"/> and has a
    /// supported image extension. Used to reuse a previously downloaded remote avatar.
    /// </summary>
    internal string? FindByStem(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem))
        {
            return null;
        }

        foreach (var extension in new[] { ".jpg", ".png", ".gif", ".bmp", ".webp" })
        {
            var relative = FolderName + "/" + stem + extension;
            var absolute = Resolve(relative);
            if (absolute is not null && File.Exists(absolute) && new FileInfo(absolute).Length > 0)
            {
                return relative;
            }
        }

        return null;
    }

    /// <summary>
    /// Writes validated image bytes under a generated, safe file name and returns the path
    /// relative to the data folder. The name is fully controlled by the caller, never by a URL.
    /// </summary>
    internal string? WriteRemote(string fileName, ReadOnlySpan<byte> content)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            fileName.Contains('/') ||
            fileName.Contains('\\') ||
            fileName.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        var destination = Path.Combine(AvatarDirectory, fileName);

        try
        {
            Directory.CreateDirectory(AvatarDirectory);
            using var stream = new FileStream(
                destination,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None);
            stream.Write(content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDelete(destination);
            return null;
        }

        return FolderName + "/" + fileName;
    }

    /// <summary>
    /// Stores validated image bytes that came from a library archive under a newly generated,
    /// safe file name. The archive path is never reused, so an imported name cannot escape the
    /// avatar folder or collide with an existing file.
    /// </summary>
    internal string? StoreImported(ReadOnlySpan<byte> content)
    {
        if (content.Length == 0 || content.Length > MaxBytes)
        {
            return null;
        }

        var extension = DetectExtension(content);
        if (extension is null)
        {
            return null;
        }

        var fileName = Guid.NewGuid().ToString("N") + extension;
        var destination = Path.Combine(AvatarDirectory, fileName);

        try
        {
            Directory.CreateDirectory(AvatarDirectory);
            using var stream = new FileStream(
                destination,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            stream.Write(content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDelete(destination);
            return null;
        }

        return FolderName + "/" + fileName;
    }

    private static async Task<string?> DetectExtensionAsync(string path, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderLength];

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);

        var read = await stream.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);

        return DetectExtension(header.AsSpan(0, read));
    }

    /// <summary>Detects a supported image extension from the leading bytes, or <c>null</c>.</summary>
    internal static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ".jpg";
        }

        if (header.Length >= PngSignature.Length && header[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return ".png";
        }

        if (header.Length >= Gif87.Length &&
            (header[..Gif87.Length].SequenceEqual(Gif87) || header[..Gif89.Length].SequenceEqual(Gif89)))
        {
            return ".gif";
        }

        if (header.Length >= 2 && header[0] == (byte)'B' && header[1] == (byte)'M')
        {
            return ".bmp";
        }

        if (header.Length >= 12 &&
            header[..4].SequenceEqual(Riff) &&
            header[8..12].SequenceEqual(Webp))
        {
            return ".webp";
        }

        return null;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A leftover cached image is harmless and is cleaned up by the user's data folder.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
