using Avalonia.Controls;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Moves one channel to another category.</summary>
public partial class ChannelCategoryDialog : Window
{
    private ChannelCategoryViewModel? _viewModel;

    public ChannelCategoryDialog()
    {
        InitializeComponent();
    }

    public ChannelCategoryDialog(ChannelCategoryViewModel viewModel)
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
