using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>One entry in the import mode picker.</summary>
public sealed record ImportModeOption(LibraryImportMode Mode, string Label);

/// <summary>One entry in the duplicate strategy picker.</summary>
public sealed record DuplicateStrategyOption(LibraryDuplicateStrategy Strategy, string Label);

/// <summary>
/// Read-only preview of an archive plus the three user choices. Every change recomputes the plan,
/// and nothing is applied until the user confirms. The dialog only displays this view model.
/// </summary>
public sealed partial class ImportPreviewViewModel : ViewModelBase
{
    private const int MaxWarningLines = 50;

    private readonly ILocalizationService _localization;
    private readonly LibraryTransferService _transfer;
    private readonly bool _isRestore;

    [ObservableProperty]
    private ImportModeOption? _selectedMode;

    [ObservableProperty]
    private DuplicateStrategyOption? _selectedStrategy;

    [ObservableProperty]
    private bool _importAppearance;

    [ObservableProperty]
    private bool _replaceConfirmed;

    [ObservableProperty]
    private LibraryImportPlan _plan = null!;

    public ImportPreviewViewModel(
        ILocalizationService localization,
        LibraryTransferService transfer,
        LibraryArchivePackage package,
        bool isRestore = false,
        LibraryImportOptions? initial = null)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
        Package = package ?? throw new ArgumentNullException(nameof(package));
        _isRestore = isRestore;

        Modes = new[]
        {
            new ImportModeOption(LibraryImportMode.Merge, localization.Get("Library.Mode.Merge")),
            new ImportModeOption(LibraryImportMode.Replace, localization.Get("Library.Mode.Replace")),
        };

        Strategies = new[]
        {
            new DuplicateStrategyOption(
                LibraryDuplicateStrategy.KeepExisting,
                localization.Get("Library.Duplicates.Keep")),
            new DuplicateStrategyOption(
                LibraryDuplicateStrategy.ReplaceWithImported,
                localization.Get("Library.Duplicates.Replace")),
        };

        var mode = isRestore ? LibraryImportMode.Replace : initial?.Mode ?? LibraryImportMode.Merge;
        var strategy = initial?.DuplicateStrategy ?? LibraryDuplicateStrategy.KeepExisting;

        _selectedMode = Modes.First(option => option.Mode == mode);
        _selectedStrategy = Strategies.First(option => option.Strategy == strategy);
        _importAppearance = isRestore || initial?.ImportAppearance == true;

        Recompute();
    }

    public event EventHandler<LibraryImportPlan?>? CloseRequested;

    public LibraryArchivePackage Package { get; }

    public IReadOnlyList<ImportModeOption> Modes { get; }

    public IReadOnlyList<DuplicateStrategyOption> Strategies { get; }

    public bool IsRestore => _isRestore;

    public bool CanChooseMode => !_isRestore;

    public bool IsReplaceMode => SelectedMode?.Mode == LibraryImportMode.Replace;

    public bool CanImport => !IsReplaceMode || ReplaceConfirmed;

    public string Title => _localization.Get(_isRestore ? "Library.Restore.Title" : "Library.Import.Title");

    public string ManifestText
    {
        get
        {
            var culture = LocalizedFormat.CultureFor(_localization.CurrentLanguage);
            return LocalizedFormat.Format(
                _localization,
                "Library.Manifest",
                Package.Manifest.AppVersion,
                Package.Manifest.ExportedAt.ToLocalTime().ToString("g", culture));
        }
    }

    public IReadOnlyList<TextLine> WarningLines => BuildWarningLines();

    public bool HasWarnings => WarningLines.Count > 0;

    partial void OnSelectedModeChanged(ImportModeOption? value)
    {
        ReplaceConfirmed = false;
        OnPropertyChanged(nameof(IsReplaceMode));
        OnPropertyChanged(nameof(CanImport));
        Recompute();
    }

    partial void OnSelectedStrategyChanged(DuplicateStrategyOption? value) => Recompute();

    partial void OnImportAppearanceChanged(bool value) => Recompute();

    partial void OnReplaceConfirmedChanged(bool value) => OnPropertyChanged(nameof(CanImport));

    [RelayCommand]
    private void Confirm()
    {
        if (CanImport)
        {
            CloseRequested?.Invoke(this, Plan);
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, null);

    private void Recompute()
    {
        var options = new LibraryImportOptions(
            SelectedMode?.Mode ?? LibraryImportMode.Merge,
            SelectedStrategy?.Strategy ?? LibraryDuplicateStrategy.KeepExisting,
            ImportAppearance);

        Plan = _transfer.Plan(Package, options);
        OnPropertyChanged(nameof(WarningLines));
        OnPropertyChanged(nameof(HasWarnings));
    }

    private IReadOnlyList<TextLine> BuildWarningLines()
    {
        return Plan.Warnings
            .GroupBy(warning => (warning.Code, warning.Detail))
            .Select(group => new LibraryArchiveWarning(
                group.Key.Code,
                group.Key.Detail,
                group.Sum(warning => warning.Count)))
            .Take(MaxWarningLines)
            .Select(warning => new TextLine(Describe(warning)))
            .ToList();
    }

    private string Describe(LibraryArchiveWarning warning)
    {
        var key = "Library.Warning." + warning.Code;
        return warning.Detail is null
            ? LocalizedFormat.Format(_localization, key, warning.Count)
            : LocalizedFormat.Format(_localization, key, warning.Detail, warning.Count);
    }
}
