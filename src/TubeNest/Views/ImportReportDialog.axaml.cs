using Avalonia.Controls;
using Avalonia.Interactivity;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Readable summary after an import: counts, skipped/failed names and the backup path.</summary>
public partial class ImportReportDialog : Window
{
    public ImportReportDialog()
    {
        InitializeComponent();
    }

    public ImportReportDialog(ImportReportViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
