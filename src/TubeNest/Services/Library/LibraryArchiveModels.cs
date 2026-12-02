namespace TubeNest.Services.Library;

/// <summary>Why an archive could not be read or applied. Mapped to a localized message by the UI.</summary>
public enum LibraryArchiveError
{
    None,
    FileNotFound,
    NotAZip,
    TooManyEntries,
    ArchiveTooLarge,
    CompressionRatioExceeded,
    DuplicateEntry,
    UnsafeEntry,
    UnknownEntry,
    MissingManifest,
    InvalidManifest,
    FutureFormat,
    InvalidJson,
    MissingChannels,
    InvalidAvatar,
    BackupFailed,
    ApplyFailed,
    RestoreFailed,
    IoError,
}

/// <summary>A rejected archive, carrying the failure reason and the offending entry when known.</summary>
public sealed class LibraryArchiveException : Exception
{
    public LibraryArchiveException(LibraryArchiveError error, string? entryName = null)
        : base(error.ToString())
    {
        Error = error;
        EntryName = entryName;
    }

    public LibraryArchiveError Error { get; }

    public string? EntryName { get; }

    /// <summary>Backup written before a failed apply, so the user can restore it manually.</summary>
    public string? BackupPath { get; init; }
}

/// <summary>Non-fatal problems found while reading or planning, shown in the preview and report.</summary>
public enum LibraryArchiveWarningCode
{
    RejectedChannels,
    RejectedCategories,
    UnknownBuiltInCategory,
    MissingAvatar,
    InvalidAvatar,
    CredentialsIgnored,
    MissingCategories,
    MissingSettings,
    MissingManifest,
    DuplicateInArchive,
    InvalidAppearance,
    AppearanceNotApplied,
}

/// <summary>One warning, with an optional detail (category ID, channel name, …) and occurrence count.</summary>
public sealed record LibraryArchiveWarning(
    LibraryArchiveWarningCode Code,
    string? Detail = null,
    int Count = 1);

/// <summary>The coarse stages used by the progress UI. The view model owns the localized text.</summary>
public enum LibraryArchiveStage
{
    Preparing,
    Reading,
    Validating,
    Writing,
    BackingUp,
    Applying,
    Done,
}

/// <summary>Progress for an export or import operation.</summary>
public readonly record struct LibraryArchiveProgress(
    LibraryArchiveStage Stage,
    int Completed,
    int Total)
{
    public double Fraction => Total <= 0 ? 0 : Math.Clamp((double)Completed / Total, 0, 1);
}
