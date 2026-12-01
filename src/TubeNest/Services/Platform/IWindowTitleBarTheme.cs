using Avalonia.Controls;

namespace TubeNest.Services.Platform;

/// <summary>
/// Matches the native window frame to the application theme where the platform allows it.
/// Abstracted so shared code never calls a Windows-only API directly.
/// </summary>
public interface IWindowTitleBarTheme
{
    /// <summary>
    /// Requests a light or dark native title bar for <paramref name="window"/>. Implementations
    /// must ignore calls they cannot satisfy instead of throwing.
    /// </summary>
    void Apply(Window window, bool dark);
}
