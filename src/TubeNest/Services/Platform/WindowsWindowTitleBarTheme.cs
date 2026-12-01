using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace TubeNest.Services.Platform;

/// <summary>
/// Asks DWM for a dark or light native title bar on Windows 10 1809 and later.
/// </summary>
/// <remarks>
/// The P/Invoke lives in this single platform class. Shared code only sees
/// <see cref="IWindowTitleBarTheme"/>, and every call is guarded by the runtime check, so the
/// class is never invoked on another operating system. Windows versions that do not know the
/// attribute simply return an error code, which is ignored.
/// </remarks>
public sealed class WindowsWindowTitleBarTheme : IWindowTitleBarTheme
{
    /// <summary>DWMWA_USE_IMMERSIVE_DARK_MODE, available since Windows 10 20H1.</summary>
    private const int UseImmersiveDarkMode = 20;

    /// <summary>The pre-20H1 attribute number still honoured by some Windows 10 builds.</summary>
    private const int UseImmersiveDarkModeLegacy = 19;

    public void Apply(Window window, bool dark)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
        {
            // The window is not shown yet (or the compositor is unavailable): nothing to do.
            return;
        }

        var value = dark ? 1 : 0;
        var result = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref value, sizeof(int));
        if (result != 0)
        {
            DwmSetWindowAttribute(handle, UseImmersiveDarkModeLegacy, ref value, sizeof(int));
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr windowHandle,
        int attribute,
        ref int attributeValue,
        int attributeSize);
}
