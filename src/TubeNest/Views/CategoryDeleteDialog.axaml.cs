using Avalonia.Controls;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// Confirms a category deletion and chooses where its channels go. Cancelling keeps both the
/// category and its channels untouched.
/// </summary>
public partial class CategoryDeleteDialog : Window
{
    private CategoryDeleteViewModel? _viewModel;

    public CategoryDeleteDialog()
    {
        InitializeComponent();
    }

    public CategoryDeleteDialog(CategoryDeleteViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Closed += OnClosed;
    }

    private void OnCloseRequested(object? sender, bool deleted) => Close(deleted);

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
