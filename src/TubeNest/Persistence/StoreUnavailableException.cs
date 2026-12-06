namespace TubeNest.Persistence;

/// <summary>
/// Raised internally when a persistence write is attempted after a failed load. The original
/// file is preserved; the caller is expected to surface the failure instead of retrying blindly.
/// </summary>
public sealed class StoreUnavailableException : IOException
{
    public StoreUnavailableException(string path, Exception? innerException = null)
        : base($"The data file could not be read and must not be overwritten: {path}", innerException)
    {
        Path = path;
    }

    /// <summary>Absolute path of the file whose load failed.</summary>
    public string Path { get; }
}
