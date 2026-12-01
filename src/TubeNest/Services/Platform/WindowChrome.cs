using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace TubeNest.Services.Platform;

/// <summary>
/// Single entry point that gives every window the reusable themed title bar.
/// Enabled once in the application styles, so individual windows only declare their content.
/// </summary>
public static class WindowChrome
{
    /// <summary>
    /// Height of the themed title bar, in device-independent pixels. The decorations theme draws
    /// a strip of this height and the platform hint reserves it, so the content margin always
    /// matches what is painted on top of the window.
    /// </summary>
    public const double TitleBarHeight = 36;

    /// <summary>Enables the themed client-area decorations for a window.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<Window, bool>("IsEnabled", typeof(WindowChrome));

    private static readonly ConditionalWeakTable<Window, object> Attached = new();
    private static IWindowChrome _service = CreateDefault();

    static WindowChrome()
    {
        IsEnabledProperty.Changed.AddClassHandler<Window>((window, args) =>
        {
            if (args.GetNewValue<bool>())
            {
                Attach(window);
            }
        });
    }

    /// <summary>
    /// The platform implementation. Internal so headless tests can substitute a recording one;
    /// the default is chosen from the operating system.
    /// </summary>
    internal static IWindowChrome Service
    {
        get => _service;
        set => _service = value ?? throw new ArgumentNullException(nameof(value));
    }

    public static bool GetIsEnabled(Window window) => window.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(Window window, bool value) => window.SetValue(IsEnabledProperty, value);

    /// <summary>Restores the platform default implementation (used between tests).</summary>
    internal static void ResetService() => _service = CreateDefault();

    private static IWindowChrome CreateDefault() =>
        OperatingSystem.IsWindows() ? new WindowsWindowChrome() : new NullWindowChrome();

    private static void Attach(Window window)
    {
        if (!Attached.TryAdd(window, new object()))
        {
            return;
        }

        void OnOpened(object? sender, EventArgs e) =>
            Service.UpdateTheme(window, window.ActualThemeVariant == ThemeVariant.Dark);

        void OnThemeChanged(object? sender, EventArgs e) =>
            Service.UpdateTheme(window, window.ActualThemeVariant == ThemeVariant.Dark);

        void OnClosed(object? sender, EventArgs e)
        {
            window.Opened -= OnOpened;
            window.ActualThemeVariantChanged -= OnThemeChanged;
            window.Closed -= OnClosed;
            Attached.Remove(window);
        }

        window.Opened += OnOpened;
        window.ActualThemeVariantChanged += OnThemeChanged;
        window.Closed += OnClosed;

        // Apply before the window is shown so the first frame already has the themed title bar.
        Apply(window);
    }

    private static void Apply(Window window)
    {
        Service.Apply(window);
        Service.UpdateTheme(window, window.ActualThemeVariant == ThemeVariant.Dark);
    }
}
