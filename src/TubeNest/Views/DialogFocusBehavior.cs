using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace TubeNest.Views;

/// <summary>
/// Gives every modal dialog a predictable initial focus. A control named <c>InitialFocus</c>
/// wins; otherwise the first text field, then the first picker, then the first button. Dialogs
/// mark their safe default (usually Cancel for a destructive confirmation) as that control.
/// </summary>
public static class DialogFocusBehavior
{
    /// <summary>Attached flag set by the <c>Window.dialog</c> style.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<Window, bool>(
            "IsEnabled",
            typeof(DialogFocusBehavior),
            defaultValue: false);

    static DialogFocusBehavior()
    {
        IsEnabledProperty.Changed.AddClassHandler<Window>((window, change) =>
        {
            if (change.NewValue is true)
            {
                window.Opened += OnOpened;
            }
            else
            {
                window.Opened -= OnOpened;
            }
        });
    }

    public static bool GetIsEnabled(Window window) => window.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(Window window, bool value) => window.SetValue(IsEnabledProperty, value);

    private static void OnOpened(object? sender, EventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        // Opening completes after the visual tree is measured, so defer one input turn.
        Dispatcher.UIThread.Post(
            () => FindInitialFocus(window)?.Focus(),
            DispatcherPriority.Input);
    }

    /// <summary>Resolves the control that should receive focus when the dialog opens.</summary>
    public static Control? FindInitialFocus(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (window.FindControl<Control>("InitialFocus") is { Focusable: true } preferred &&
            preferred.IsEffectivelyEnabled)
        {
            return preferred;
        }

        var focusable = window.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control.Focusable &&
                              control.IsEffectivelyEnabled &&
                              control.IsEffectivelyVisible)
            .ToList();

        return focusable.OfType<TextBox>().FirstOrDefault()
               ?? (Control?)focusable.OfType<ComboBox>().FirstOrDefault()
               ?? focusable.OfType<Button>().FirstOrDefault();
    }
}
