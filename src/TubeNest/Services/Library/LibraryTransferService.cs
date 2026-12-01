namespace TubeNest.Services.Library;

/// <summary>
/// Small façade used by the UI: export, read, plan, apply and list backups. Keeping the UI on this
/// single type means the dialog code never has to know how the archive is built or validated.
/// </summary>
public sealed class LibraryTransferService
{
    private readonly LibraryArchiveExporter _exporter;
    private readonly LibraryArchiveReader _reader;
    private readonly LibraryImportPlanner _planner;
    private readonly LibraryImportApplier _applier;
    private readonly LibraryBackupService _backups;

    public LibraryTransferService(
        LibraryArchiveExporter exporter,
        LibraryArchiveReader reader,
        LibraryImportPlanner planner,
        LibraryImportApplier applier,
        LibraryBackupService backups)
    {
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _applier = applier ?? throw new ArgumentNullException(nameof(applier));
        _backups = backups ?? throw new ArgumentNullException(nameof(backups));
    }

    public string BackupDirectory => _backups.BackupDirectory;

    public Task<LibraryExportResult> ExportAsync(
        string destinationPath,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        _exporter.ExportAsync(destinationPath, progress, cancellationToken);

    public Task<LibraryArchivePackage> ReadAsync(
        string archivePath,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        _reader.ReadAsync(archivePath, progress, cancellationToken);

    public LibraryImportPlan Plan(LibraryArchivePackage package, LibraryImportOptions options) =>
        _planner.Plan(package, options);

    public Task<LibraryImportReport> ApplyAsync(
        LibraryArchivePackage package,
        LibraryImportPlan plan,
        IProgress<LibraryArchiveProgress>? progress = null,
        CancellationToken cancellationToken = default) =>
        _applier.ApplyAsync(package, plan, progress, cancellationToken);

    public IReadOnlyList<LibraryBackupInfo> ListBackups() => _backups.List();
}
