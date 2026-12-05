using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>Localized About window: version, runtime facts, links and the local data folder.</summary>
public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
    }

    public AboutWindow(AboutViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    private async void OnRepositoryClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel viewModel)
        {
            await ExternalLauncher.LaunchUriAsync(TopLevel.GetTopLevel(this), viewModel.RepositoryUri);
        }
    }

    private async void OnLicenseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel viewModel)
        {
            await ExternalLauncher.LaunchUriAsync(TopLevel.GetTopLevel(this), viewModel.LicenseUri);
        }
    }

    private async void OnOpenDataFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel viewModel)
        {
            await ExternalLauncher.OpenDirectoryAsync(TopLevel.GetTopLevel(this), viewModel.DataDirectory);
        }
    }

    private async void OnCopyDiagnosticsClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (DataContext is not AboutViewModel viewModel || clipboard is null)
        {
            return;
        }

        try
        {
            await clipboard.SetValueAsync(DataFormat.Text, viewModel.DiagnosticText);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException)
        {
            // Clipboard access can be denied by the platform; the text remains selectable above.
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
