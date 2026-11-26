using Avalonia.Controls;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Modal editor for a custom category. The view model validates and saves.</summary>
public partial class CategoryEditorDialog : Window
{
    private CategoryEditorViewModel? _viewModel;

    public CategoryEditorDialog()
    {
        InitializeComponent();
    }

    public CategoryEditorDialog(CategoryEditorViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Closed += OnClosed;
    }

    private void OnCloseRequested(object? sender, bool saved) => Close(saved);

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
