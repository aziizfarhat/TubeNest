using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using TubeNest.Helpers;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// Localized dialog shown for an unhandled exception. It keeps the application alive and offers
/// a scrubbed copy of the details plus the log folder, without exposing secrets or library data.
/// </summary>
public partial class UnexpectedErrorWindow : Window
{
    public UnexpectedErrorWindow()
    {
        InitializeComponent();
        AppDirection.Apply(this);
    }

    public UnexpectedErrorWindow(UnexpectedErrorViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    private async void OnOpenLogFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is UnexpectedErrorViewModel viewModel)
        {
            await ExternalLauncher.OpenDirectoryAsync(TopLevel.GetTopLevel(this), viewModel.LogFolder);
        }
    }

    private async void OnCopyDetailsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not UnexpectedErrorViewModel viewModel)
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            viewModel.MarkCopied(success: false);
            return;
        }

        try
        {
            await clipboard.SetValueAsync(DataFormat.Text, viewModel.DiagnosticText);
            viewModel.MarkCopied(success: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException)
        {
            viewModel.MarkCopied(success: false);
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }
}
