using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace TubeNest.Services.Platform;

/// <summary>
/// Opens URLs and folders through the platform launcher, with a shell fallback when Avalonia
/// does not provide one. Failures are reported as <c>false</c> instead of escaping into an
/// <c>async void</c> event handler: the app must never crash because a browser is missing.
/// </summary>
public static class ExternalLauncher
{
    /// <summary>Opens <paramref name="uri"/> in the user's default browser.</summary>
    public static async Task<bool> LaunchUriAsync(TopLevel? topLevel, Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);

        try
        {
            if (topLevel?.Launcher is { } launcher)
            {
                return await launcher.LaunchUriAsync(uri);
            }

            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException
                                              or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Opens a directory in the platform file manager, creating it when necessary.</summary>
    public static async Task<bool> OpenDirectoryAsync(TopLevel? topLevel, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(path);

            if (topLevel?.Launcher is not { } launcher)
            {
                return false;
            }

            return await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException
                                              or ArgumentException)
        {
            return false;
        }
    }
}
