namespace TubeNest.Persistence;

/// <summary>
/// Health of the most recent read of one persisted document. The distinction matters: a missing
/// file is a normal fresh profile, while a file that exists but could not be read must never be
/// overwritten with defaults or sample data.
/// </summary>
public enum StoreLoadStatus
{
    /// <summary>Not a file store, or no load has happened yet.</summary>
    Unknown,

    /// <summary>No file existed (fresh profile).</summary>
    Missing,

    /// <summary>The file was read and parsed normally.</summary>
    Loaded,

    /// <summary>
    /// A file existed but could not be used. A best-effort copy was kept beside it and the
    /// application continues with safe defaults or an empty library.
    /// </summary>
    Recovered,

    /// <summary>
    /// A file existed but could not be read at all (for example a locked disk or denied access).
    /// Writing is refused until a successful retry of the load.
    /// </summary>
    Failed,
}
