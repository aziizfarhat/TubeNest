using System.Runtime.InteropServices;

namespace TubeNest.Services.Platform;

/// <summary>
/// Reads the Windows "show animations" accessibility preference. When it is off, the shell skips
/// ghost/neighbour transitions and places cards instantly, as the operating system asks. On other
/// platforms the setting is not exposed here, so animations stay enabled.
/// </summary>
public static class ReducedMotion
{
    /// <summary>SPI_GETCLIENTAREAANIMATION: 0 when the user disabled client-area animations.</summary>
    private const uint GetClientAreaAnimation = 0x1042;

    public static bool IsEnabled()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            return SystemParametersInfo(GetClientAreaAnimation, 0, out var enabled, 0) &&
                   enabled == 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(
        uint action,
        uint parameter,
        out int value,
        uint update);
}
