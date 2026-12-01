using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

public partial class SettingsDialog : Window
{
    private readonly IWindowTitleBarTheme? _titleBarTheme;

    public SettingsDialog()
    {
        InitializeComponent();
    }

    public SettingsDialog(SettingsViewModel viewModel, IWindowTitleBarTheme? titleBarTheme = null)
        : this()
    {
        DataContext = viewModel;
        _titleBarTheme = titleBarTheme;

        if (titleBarTheme is not null)
        {
            Opened += OnTitleBarThemeChanged;
            ActualThemeVariantChanged += OnTitleBarThemeChanged;
            Closed += OnClosed;
        }
    }

    private void OnTitleBarThemeChanged(object? sender, EventArgs e) =>
        _titleBarTheme?.Apply(this, ActualThemeVariant == ThemeVariant.Dark);

    private void OnClosed(object? sender, EventArgs e)
    {
        Opened -= OnTitleBarThemeChanged;
        ActualThemeVariantChanged -= OnTitleBarThemeChanged;
        Closed -= OnClosed;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
