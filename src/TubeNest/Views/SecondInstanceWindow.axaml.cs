using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TubeNest.Views;

/// <summary>Shown by a second launch so the user learns why the window did not open.</summary>
public partial class SecondInstanceWindow : Window
{
    public SecondInstanceWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
