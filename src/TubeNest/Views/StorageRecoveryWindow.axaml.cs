using Avalonia.Controls;
using Avalonia.Interactivity;
using TubeNest.Helpers;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// Blocking startup recovery screen. It never writes the unreadable files; retry rebuilds the
/// services and only then shows the main window.
/// </summary>
public partial class StorageRecoveryWindow : Window
{
    public StorageRecoveryWindow()
    {
        InitializeComponent();
        AppDirection.Apply(this);
    }

    public StorageRecoveryWindow(StorageRecoveryViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    private void OnRetryClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StorageRecoveryViewModel viewModel)
        {
            viewModel.RequestRetry();
        }
    }

    private void OnQuitClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StorageRecoveryViewModel viewModel)
        {
            viewModel.RequestQuit();
        }
    }

    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StorageRecoveryViewModel viewModel)
        {
            await ExternalLauncher.OpenDirectoryAsync(TopLevel.GetTopLevel(this), viewModel.DataDirectory);
        }
    }
}
