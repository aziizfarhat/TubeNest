using System.Text;

namespace TubeNest.Infrastructure;

/// <summary>
/// Cross-platform single-instance guard built on an exclusive lock file in the data folder.
/// </summary>
/// <remarks>
/// The guard uses only <see cref="FileStream"/> sharing semantics, so it behaves the same on
/// Windows, Linux and macOS. The operating system releases the handle when the process exits,
/// which means a file left behind by a crash does not block the next launch: the next process
/// simply opens it again. The file is a marker, not a lock protocol of its own.
/// </remarks>
public sealed class SingleInstanceGuard : IDisposable
{
    /// <summary>Name of the lock file inside the data folder.</summary>
    public const string LockFileName = "tubenest.lock";

    private FileStream? _stream;

    private SingleInstanceGuard(string path, FileStream stream)
    {
        LockFilePath = path;
        _stream = stream;
    }

    /// <summary>Absolute path of the lock file, useful for diagnostics.</summary>
    public string LockFilePath { get; }

    /// <summary>
    /// Tries to become the only instance for <paramref name="dataDirectory"/>.
    /// </summary>
    /// <param name="dataDirectory">Data folder that identifies the profile.</param>
    /// <param name="guard">
    /// The held guard when this process owns the profile; <c>null</c> when another instance owns
    /// it or when the folder is not writable (the app still starts and reports the save failure
    /// through the normal persistence path).
    /// </param>
    /// <returns><c>true</c> when this process may start; <c>false</c> when another instance runs.</returns>
    public static bool TryAcquire(string dataDirectory, out SingleInstanceGuard? guard)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        guard = null;
        var path = Path.Combine(dataDirectory, LockFileName);

        try
        {
            Directory.CreateDirectory(dataDirectory);

            var stream = new FileStream(
                path,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 64,
                FileOptions.None);

            TryWriteOwner(stream);
            guard = new SingleInstanceGuard(path, stream);
            return true;
        }
        catch (IOException exception) when (IsSharingViolation(exception))
        {
            // The handle is held by another process: this is the normal second-launch path.
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or NotSupportedException)
        {
            // A read-only or otherwise unavailable folder must not prevent startup. Persistence
            // already reports its own failures; the app can still be used read-only.
            AppLog.Write(
                "single-instance",
                $"Lock unavailable ({exception.GetType().Name}); starting without a guard.");
            return true;
        }
    }

    public void Dispose()
    {
        var stream = _stream;
        _stream = null;

        if (stream is null)
        {
            return;
        }

        try
        {
            stream.Dispose();
        }
        catch (IOException)
        {
            // Closing the handle is all that matters.
        }

        // The marker file is intentionally left behind. Deleting it after releasing the handle
        // would race a process that has just acquired the lock (on Unix a delete succeeds even
        // while another process holds the file). A leftover marker is harmless: the next launch
        // opens it again and the operating system released the previous handle on process exit.
    }

    private static void TryWriteOwner(FileStream stream)
    {
        try
        {
            stream.SetLength(0);
            var owner = Encoding.UTF8.GetBytes(
                $"pid={Environment.ProcessId}{Environment.NewLine}started={DateTimeOffset.UtcNow:O}{Environment.NewLine}");
            stream.Write(owner, 0, owner.Length);
            stream.Flush();
        }
        catch (IOException)
        {
            // The lock is what matters; the owner text is only a diagnostic hint.
        }
    }

    /// <summary>
    /// Windows reports a held <c>FileShare.None</c> handle as a sharing violation; Unix reports
    /// the same condition as a generic I/O error. Both are treated as "already running".
    /// </summary>
    private static bool IsSharingViolation(IOException exception) =>
        exception.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021) ||
        exception.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase) ||
        exception.Message.Contains("sharing violation", StringComparison.OrdinalIgnoreCase);
}
