using Avalonia.Controls;
using Avalonia.Input;
using TubeNest.ViewModels;

namespace TubeNest.Views;

public partial class MainWindow : Window
{
    private readonly SettingsViewModel? _settings;
    private bool _isSettingsOpen;

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(MainWindowViewModel viewModel, SettingsViewModel settings)
        : this()
    {
        _settings = settings;
        DataContext = viewModel;

        viewModel.SettingsRequested += OnSettingsRequested;
        Closed += (_, _) => viewModel.SettingsRequested -= OnSettingsRequested;
    }

    private async void OnSettingsRequested(object? sender, EventArgs e)
    {
        if (_settings is null || _isSettingsOpen)
        {
            return;
        }

        _isSettingsOpen = true;
        try
        {
            await new SettingsDialog(_settings).ShowDialog(this);
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    /// <summary>
    /// Single click selects a channel. Opening the channel belongs to Phase 5, so no
    /// double-click handler is wired yet.
    /// </summary>
    private void OnChannelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel &&
            sender is Control { DataContext: ChannelViewModel channel })
        {
            viewModel.SelectedChannel = channel;
        }
    }
}
