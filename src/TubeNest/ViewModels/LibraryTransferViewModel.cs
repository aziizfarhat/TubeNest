using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Helpers;
using TubeNest.Infrastructure;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>One selectable automatic backup.</summary>
public sealed class LibraryBackupOption
{
    public LibraryBackupOption(LibraryBackupInfo info)
    {
        Info = info ?? throw new ArgumentNullException(nameof(info));
        DisplayName = $"{info.CreatedAt.LocalDateTime:g} · {TextDirection.Isolate(info.FileName)}";
    }

    public LibraryBackupInfo Info { get; }

    public string Path => Info.Path;

    public string DisplayName { get; }
}

/// <summary>
/// Inline export/import state for the Settings dialog: progress, cancellation, readable status
/// and the backup list. All heavy work stays in <see cref="LibraryTransferService"/>.
/// </summary>
public sealed partial class LibraryTransferViewModel : ViewModelBase
{
    private readonly LibraryTransferService? _transfer;
    private readonly ILocalizationService _localization;

    private CancellationTokenSource? _cancellation;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private LibraryBackupOption? _selectedBackup;

    public LibraryTransferViewModel(LibraryTransferService? transfer, ILocalizationService localization)
    {
        _transfer = transfer;
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        RefreshBackups();
    }

    public ObservableCollection<LibraryBackupOption> Backups { get; } = new();

    public bool IsAvailable => _transfer is not null;

    public bool HasBackups => Backups.Count > 0;

    public bool CanStart => IsAvailable && !IsBusy;

    public bool CanRestore => IsAvailable && !IsBusy && SelectedBackup is not null;

    public bool CanCancel => IsBusy;

    public string BackupDirectory => _transfer?.BackupDirectory ?? string.Empty;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanRestore));
        OnPropertyChanged(nameof(CanCancel));
    }

    partial void OnSelectedBackupChanged(LibraryBackupOption? value) =>
        OnPropertyChanged(nameof(CanRestore));

    /// <summary>Reloads the automatic backups shown in the restore picker.</summary>
    public void RefreshBackups()
    {
        Backups.Clear();
        if (_transfer is null)
        {
            OnPropertyChanged(nameof(HasBackups));
            OnPropertyChanged(nameof(CanRestore));
            return;
        }

        foreach (var backup in _transfer.ListBackups())
        {
            Backups.Add(new LibraryBackupOption(backup));
        }

        OnPropertyChanged(nameof(HasBackups));
        OnPropertyChanged(nameof(CanRestore));
    }

    public async Task<LibraryExportResult?> ExportAsync(string path)
    {
        if (_transfer is null)
        {
            return null;
        }

        Begin();
        try
        {
            var result = await _transfer
                .ExportAsync(path, CreateProgress(), _cancellation!.Token)
                .ConfigureAwait(true);

            StatusText = LocalizedFormat.Format(
                _localization,
                "Library.Export.Success",
                result.Channels,
                result.Categories,
                result.Avatars);
            return result;
        }
        catch (OperationCanceledException)
        {
            StatusText = _localization.Get("Library.Cancelled");
            return null;
        }
        catch (LibraryArchiveException exception)
        {
            LogExpectedRejection("library-export", exception);
            ShowError(exception);
            return null;
        }
        catch (Exception exception)
        {
            AppLog.Error("library-export", exception);
            ShowError();
            return null;
        }
        finally
        {
            End();
        }
    }

    public async Task<LibraryArchivePackage?> ReadAsync(string path)
    {
        if (_transfer is null)
        {
            return null;
        }

        Begin();
        try
        {
            var package = await _transfer
                .ReadAsync(path, CreateProgress(), _cancellation!.Token)
                .ConfigureAwait(true);

            StatusText = _localization.Get("Library.Read.Success");
            return package;
        }
        catch (OperationCanceledException)
        {
            StatusText = _localization.Get("Library.Cancelled");
            return null;
        }
        catch (LibraryArchiveException exception)
        {
            LogExpectedRejection("library-read", exception);
            ShowError(exception);
            return null;
        }
        catch (Exception exception)
        {
            AppLog.Error("library-read", exception);
            ShowError();
            return null;
        }
        finally
        {
            End();
        }
    }

    public async Task<LibraryImportReport?> ApplyAsync(
        LibraryArchivePackage package,
        LibraryImportPlan plan)
    {
        if (_transfer is null)
        {
            return null;
        }

        Begin();
        try
        {
            var report = await _transfer
                .ApplyAsync(package, plan, CreateProgress(), _cancellation!.Token)
                .ConfigureAwait(true);

            StatusText = _localization.Get("Library.Import.Success");
            RefreshBackups();
            return report;
        }
        catch (OperationCanceledException)
        {
            StatusText = _localization.Get("Library.Cancelled");
            return null;
        }
        catch (LibraryArchiveException exception)
        {
            LogExpectedRejection("library-import", exception);
            ShowError(exception);
            return null;
        }
        catch (Exception exception)
        {
            AppLog.Error("library-import", exception);
            ShowError();
            return null;
        }
        finally
        {
            End();
        }
    }

    [RelayCommand]
    private void Cancel() => _cancellation?.Cancel();

    public void ShowError(LibraryArchiveException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        HasError = true;
        var message = _localization.Get("Library.Error." + exception.Error);

        if (!string.IsNullOrWhiteSpace(exception.EntryName))
        {
            message += " " + LocalizedFormat.Format(
                _localization,
                "Library.Error.Entry",
                exception.EntryName);
        }

        if (!string.IsNullOrWhiteSpace(exception.BackupPath))
        {
            message += " " + LocalizedFormat.Format(
                _localization,
                "Library.Error.Backup",
                exception.BackupPath);
        }

        ErrorMessage = message;
    }

    public void ShowError()
    {
        HasError = true;
        ErrorMessage = _localization.Get("Library.Error.Unexpected");
    }

    /// <summary>
    /// An expected archive rejection is user input, not an application crash: one line with the
    /// error code is enough, and a stack trace would only add noise to the log.
    /// </summary>
    private static void LogExpectedRejection(string source, LibraryArchiveException exception) =>
        AppLog.Write(source, $"Rejected archive: {exception.Error}.");

    public void ShowMessage(string key)
    {
        ClearError();
        StatusText = _localization.Get(key);
    }

    private void Begin()
    {
        ClearError();
        _cancellation?.Dispose();
        _cancellation = new CancellationTokenSource();
        Progress = 0;
        StatusText = string.Empty;
        IsBusy = true;
    }

    private void End()
    {
        IsBusy = false;
        _cancellation?.Dispose();
        _cancellation = null;
    }

    private void ClearError()
    {
        HasError = false;
        ErrorMessage = string.Empty;
    }

    private IProgress<LibraryArchiveProgress> CreateProgress() =>
        new Progress<LibraryArchiveProgress>(OnProgress);

    private void OnProgress(LibraryArchiveProgress progress)
    {
        Progress = progress.Fraction;
        StatusText = _localization.Get("Library.Stage." + progress.Stage);
    }
}
