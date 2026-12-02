using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace TubeNest.Persistence;

/// <summary>
/// Reads and writes a single JSON document with the persistence guarantees used by TubeNest:
/// a temporary file followed by a replacing move, writes serialized per path, and a backup
/// copy when the existing file cannot be parsed.
/// </summary>
/// <typeparam name="TDocument">Document type. Must have a parameterless constructor.</typeparam>
public sealed class JsonFileStore<TDocument>
    where TDocument : class
{
    /// <summary>
    /// One gate per absolute path. Two store instances pointed at the same file therefore
    /// serialize their writes instead of overwriting each other.
    /// </summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> PathLocks = new(StringComparer.Ordinal);

    private readonly string _path;
    private readonly string _fullPath;
    private readonly JsonSerializerOptions _options;

    public JsonFileStore(string path, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _path = path;
        _fullPath = System.IO.Path.GetFullPath(path);
        _options = options ?? PersistenceJson.Default;
    }

    /// <summary>The path this store reads and writes.</summary>
    public string Path => _fullPath;

    /// <summary>
    /// Loads the document, or returns <c>null</c> when the file is missing or unreadable.
    /// A file that cannot be parsed is copied to a timestamped <c>.bak</c> file first.
    /// </summary>
    public TDocument? Load()
    {
        var gate = PathLocks.GetOrAdd(FullPathKey(), _ => new SemaphoreSlim(1, 1));
        gate.Wait();

        try
        {
            return LoadCore();
        }
        finally
        {
            gate.Release();
        }
    }

    private TDocument? LoadCore()
    {
        if (!File.Exists(_fullPath))
        {
            return null;
        }

        string json;
        try
        {
            json = File.ReadAllText(_fullPath);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            Backup("empty");
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<TDocument>(json, _options);
        }
        catch (JsonException)
        {
            Backup("invalid-json");
            return null;
        }
        catch (NotSupportedException)
        {
            Backup("unsupported-json");
            return null;
        }
    }

    /// <summary>
    /// Serializes <paramref name="document"/> to a temporary file in the destination folder,
    /// flushes it, then replaces the target file. Writes to the same path are serialized.
    /// </summary>
    public async Task SaveAsync(TDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var directory = System.IO.Path.GetDirectoryName(_fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var gate = PathLocks.GetOrAdd(FullPathKey(), _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        string? temporaryPath = null;
        try
        {
            // The temporary file lives next to the target so the final move stays on one volume.
            temporaryPath = $"{_fullPath}.tmp-{Guid.NewGuid():N}";

            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 4096,
                             useAsync: true))
            await using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                var json = JsonSerializer.Serialize(document, _options);
                await writer.WriteAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporaryPath, _fullPath, overwrite: true);
            temporaryPath = null;
        }
        finally
        {
            if (temporaryPath is not null)
            {
                TryDelete(temporaryPath);
            }

            gate.Release();
        }
    }

    /// <summary>
    /// Copies the current file next to itself, tagged with <paramref name="reason"/> and a
    /// timestamp, so an unreadable file is never silently destroyed.
    /// </summary>
    /// <returns>The backup path, or <c>null</c> when no copy could be made.</returns>
    public string? Backup(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (!File.Exists(_fullPath))
        {
            return null;
        }

        try
        {
            var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            var backupPath = $"{_fullPath}.{reason}-{timestamp}-{Guid.NewGuid():N}.bak";
            File.Copy(_fullPath, backupPath, overwrite: false);
            return backupPath;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Normalizes the lock key where the file system is case-insensitive by default: Windows
    /// and macOS. Linux stays case-sensitive, so two genuinely different files never share a gate.
    /// </summary>
    private string FullPathKey() =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? _fullPath.ToUpperInvariant()
            : _fullPath;

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A leftover temporary file is harmless; the next write uses a fresh name.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
