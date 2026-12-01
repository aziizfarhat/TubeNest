using Avalonia.Controls;

namespace TubeNest.Services.Platform;

/// <summary>
/// Applies the client-area window chrome and keeps the native frame in sync with the theme.
/// Abstracted so shared code never calls a Windows-only API directly; platforms that have no
/// safe implementation fall back to the operating system decorations.
/// </summary>
public interface IWindowChrome
{
    /// <summary>
    /// Requests the themed title bar for <paramref name="window"/>. Implementations must be
    /// idempotent and must ignore windows they cannot decorate instead of throwing.
    /// </summary>
    void Apply(Window window);

    /// <summary>
    /// Updates the colours the platform draws outside the client area (frame and shadow).
    /// </summary>
    void UpdateTheme(Window window, bool dark);
}
