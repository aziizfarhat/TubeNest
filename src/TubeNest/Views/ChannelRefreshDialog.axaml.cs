using Avalonia.Controls;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Confirms replacing existing channel details with fresh YouTube values.</summary>
public partial class ChannelRefreshDialog : Window
{
    private ChannelRefreshViewModel? _viewModel;

    public ChannelRefreshDialog()
    {
        InitializeComponent();
    }

    public ChannelRefreshDialog(ChannelRefreshViewModel viewModel)
        : this()
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Closed += OnClosed;
    }

    private void OnCloseRequested(object? sender, bool confirmed) => Close(confirmed);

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
