using TubeNest.Services.Library;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>Readable result of an applied import: counts, skipped/failed names and the backup path.</summary>
public sealed class ImportReportViewModel : ViewModelBase
{
    private const int MaxWarningLines = 50;

    public ImportReportViewModel(ILocalizationService localization, LibraryImportReport report)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(report);

        Title = localization.Get("Library.Report.Title");
        ModeText = localization.Get(report.Mode == LibraryImportMode.Replace
            ? "Library.Mode.Replace"
            : "Library.Mode.Merge");

        ImportedChannels = report.ImportedChannels;
        SkippedDuplicates = report.SkippedDuplicates;
        ReplacedDuplicates = report.ReplacedDuplicates;
        ConflictingChannels = report.ConflictingChannels;
        FailedChannels = report.FailedChannels;
        ImportedCustomCategories = report.ImportedCustomCategories;
        MappedCategories = report.MappedCategories;
        AvatarsImported = report.AvatarsImported;
        AvatarsSkipped = report.AvatarsSkipped;

        SkippedChannelNames = report.SkippedChannelNames;
        FailedChannelNames = report.FailedChannelNames;
        SkippedLines = report.SkippedChannelNames.Select(name => new TextLine(name)).ToList();
        FailedLines = report.FailedChannelNames.Select(name => new TextLine(name)).ToList();
        BackupPath = report.BackupPath;
        BackupText = LocalizedFormat.Format(localization, "Library.Report.Backup", report.BackupPath);

        WarningLines = report.Warnings
            .GroupBy(warning => (warning.Code, warning.Detail))
            .Select(group => new LibraryArchiveWarning(
                group.Key.Code,
                group.Key.Detail,
                group.Sum(warning => warning.Count)))
            .Take(MaxWarningLines)
            .Select(warning => new TextLine(Describe(localization, warning)))
            .ToList();
    }

    public string Title { get; }

    public string ModeText { get; }

    public int ImportedChannels { get; }

    public int SkippedDuplicates { get; }

    public int ReplacedDuplicates { get; }

    public int ConflictingChannels { get; }

    public int FailedChannels { get; }

    public int ImportedCustomCategories { get; }

    public int MappedCategories { get; }

    public int AvatarsImported { get; }

    public int AvatarsSkipped { get; }

    public IReadOnlyList<string> SkippedChannelNames { get; }

    public IReadOnlyList<string> FailedChannelNames { get; }

    public IReadOnlyList<TextLine> SkippedLines { get; }

    public IReadOnlyList<TextLine> FailedLines { get; }

    public IReadOnlyList<TextLine> WarningLines { get; }

    public string BackupPath { get; }

    public string BackupText { get; }

    public bool HasSkipped => SkippedChannelNames.Count > 0;

    public bool HasFailed => FailedChannelNames.Count > 0;

    public bool HasWarnings => WarningLines.Count > 0;

    private static string Describe(ILocalizationService localization, LibraryArchiveWarning warning)
    {
        var key = "Library.Warning." + warning.Code;
        return warning.Detail is null
            ? LocalizedFormat.Format(localization, key, warning.Count)
            : LocalizedFormat.Format(localization, key, warning.Detail, warning.Count);
    }
}
