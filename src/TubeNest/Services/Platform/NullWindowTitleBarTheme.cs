using Avalonia.Controls;

namespace TubeNest.Services.Platform;

/// <summary>
/// No-op title-bar integration. Used on Linux, macOS and in headless tests, where Avalonia's
/// native decorations already follow the platform convention and no extra call is needed.
/// </summary>
public sealed class NullWindowTitleBarTheme : IWindowTitleBarTheme
{
    public void Apply(Window window, bool dark)
    {
        // Intentionally empty.
    }
}
