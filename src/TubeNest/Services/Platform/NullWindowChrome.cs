using Avalonia.Controls;

namespace TubeNest.Services.Platform;

/// <summary>
/// Safe fallback used on platforms where TubeNest keeps the native window decorations.
/// The reusable title bar theme is simply not instantiated there.
/// </summary>
public sealed class NullWindowChrome : IWindowChrome
{
    public void Apply(Window window)
    {
        // Keep the decorations the operating system provides.
    }

    public void UpdateTheme(Window window, bool dark)
    {
        // Nothing to recolour without a platform-specific frame.
    }
}
