using Avalonia.Controls;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Confirms deletion of one channel.</summary>
public partial class ChannelDeleteDialog : Window
{
    private ChannelDeleteViewModel? _viewModel;

    public ChannelDeleteDialog()
    {
        InitializeComponent();
    }

    public ChannelDeleteDialog(ChannelDeleteViewModel viewModel)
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
