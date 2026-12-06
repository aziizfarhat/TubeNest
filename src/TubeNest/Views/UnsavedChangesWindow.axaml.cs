using Avalonia.Controls;
using Avalonia.Interactivity;
using TubeNest.Helpers;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// Close warning for unsaved changes. "Retry" runs the same retry as the banner and only closes
/// the window when every queued snapshot reached the disk; "Quit anyway" closes the application.
/// </summary>
public partial class UnsavedChangesWindow : Window
{
    private readonly Func<Task<bool>>? _retry;

    public UnsavedChangesWindow()
    {
        InitializeComponent();
        AppDirection.Apply(this);
    }

    public UnsavedChangesWindow(UnsavedChangesViewModel viewModel, Func<Task<bool>> retry)
        : this()
    {
        DataContext = viewModel;
        _retry = retry;
    }

    private async void OnRetryClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not UnsavedChangesViewModel viewModel || _retry is null)
        {
            return;
        }

        viewModel.IsRetrying = true;
        try
        {
            if (await _retry())
            {
                Close(true);
                return;
            }

            viewModel.ShowStillUnsaved();
        }
        finally
        {
            viewModel.IsRetrying = false;
        }
    }

    private void OnQuitAnywayClick(object? sender, RoutedEventArgs e) => Close(false);
}
