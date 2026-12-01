using Avalonia.Controls;
using TubeNest.Services.Library;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Shows the import preview and returns the confirmed plan, or <c>null</c> on cancel.</summary>
public partial class ImportPreviewDialog : Window
{
    private ImportPreviewViewModel? _viewModel;

    public ImportPreviewDialog()
    {
        InitializeComponent();
    }

    public ImportPreviewDialog(ImportPreviewViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Closed += OnClosed;
    }

    private void OnCloseRequested(object? sender, LibraryImportPlan? plan) => Close(plan);

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel = null;
    }
}
