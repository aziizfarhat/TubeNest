namespace TubeNest.Services.Library;

/// <summary>The outcome of an applied import, shown in the report dialog.</summary>
public sealed record LibraryImportReport(
    LibraryImportMode Mode,
    int ImportedChannels,
    int SkippedDuplicates,
    int ReplacedDuplicates,
    int ConflictingChannels,
    int FailedChannels,
    int ImportedCustomCategories,
    int MappedCategories,
    int AvatarsImported,
    int AvatarsSkipped,
    IReadOnlyList<string> SkippedChannelNames,
    IReadOnlyList<string> FailedChannelNames,
    IReadOnlyList<LibraryArchiveWarning> Warnings,
    string BackupPath);
