using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TubeNest.Helpers;
using TubeNest.Infrastructure;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

public partial class SettingsDialog : Window
{
    private readonly LibraryTransferService? _transfer;

    public SettingsDialog()
    {
        InitializeComponent();
    }

    public SettingsDialog(SettingsViewModel viewModel, LibraryTransferService? transfer = null)
        : this()
    {
        DataContext = viewModel;
        _transfer = transfer;
    }

    private SettingsViewModel? ViewModel => DataContext as SettingsViewModel;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private async void OnExportLibraryClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel?.Library is not { IsAvailable: true } library ||
                TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            {
                return;
            }

            var localization = LocalizationHost.Current;
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = localization.Get("Library.Export.Title"),
                SuggestedFileName =
                    LibraryArchiveFormat.FileNamePrefix +
                    "-" +
                    DateTime.Now.ToString("yyyyMMdd") +
                    LibraryArchiveFormat.Extension,
                DefaultExtension = "zip",
                FileTypeChoices = new[] { ZipFileType() },
                ShowOverwritePrompt = true,
            });

            var path = file?.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(path))
            {
                await library.ExportAsync(path);
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("library-dialog", exception);
            ViewModel?.Library.ShowError();
        }
    }

    private async void OnImportLibraryClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel?.Library is not { IsAvailable: true } library ||
                TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            {
                return;
            }

            var localization = LocalizationHost.Current;
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = localization.Get("Library.Import.PickTitle"),
                AllowMultiple = false,
                FileTypeFilter = new[] { ZipFileType() },
            });

            var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            if (!string.IsNullOrWhiteSpace(path))
            {
                await PreviewAsync(library, path, isRestore: false);
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("library-dialog", exception);
            ViewModel?.Library.ShowError();
        }
    }

    private async void OnRestoreBackupClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel?.Library is not { IsAvailable: true } library ||
                library.SelectedBackup is not { } backup)
            {
                return;
            }

            await PreviewAsync(library, backup.Path, isRestore: true);
        }
        catch (Exception exception)
        {
            AppLog.Error("library-dialog", exception);
            ViewModel?.Library.ShowError();
        }
    }

    private async void OnOpenBackupsClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.Library is { IsAvailable: true } library)
        {
            await ExternalLauncher.OpenDirectoryAsync(TopLevel.GetTopLevel(this), library.BackupDirectory);
        }
    }

    private async Task PreviewAsync(LibraryTransferViewModel library, string path, bool isRestore)
    {
        if (_transfer is null)
        {
            return;
        }

        var package = await library.ReadAsync(path);
        if (package is null)
        {
            return;
        }

        try
        {
            var localization = LocalizationHost.Current;
            var preview = new ImportPreviewViewModel(localization, _transfer, package, isRestore);
            var previewDialog = new ImportPreviewDialog(preview);
            AppDirection.Apply(previewDialog);
            var plan = await previewDialog.ShowDialog<LibraryImportPlan?>(this);

            if (plan is null)
            {
                return;
            }

            var report = await library.ApplyAsync(package, plan);
            if (report is null)
            {
                return;
            }

            var reportDialog = new ImportReportDialog(new ImportReportViewModel(localization, report));
            AppDirection.Apply(reportDialog);
            await reportDialog.ShowDialog(this);
        }
        finally
        {
            package.Dispose();
        }
    }

    private static FilePickerFileType ZipFileType() => new("ZIP")
    {
        Patterns = new[] { "*.zip" },
        MimeTypes = new[] { "application/zip" },
    };

    protected override void OnClosed(EventArgs e)
    {
        ViewModel?.Library.CancelCommand.Execute(null);
        base.OnClosed(e);
    }
}
