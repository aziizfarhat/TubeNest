using System.Runtime.InteropServices;
using Avalonia;
using TubeNest.Infrastructure;
using TubeNest.Persistence;

namespace TubeNest.ViewModels;

/// <summary>
/// Read-only facts shown by the About window. Everything here is safe to copy into a bug report:
/// version, build configuration, runtime versions, operating system and the local data folder.
/// Secrets and the optional YouTube API key are never read or included.
/// </summary>
public sealed class AboutViewModel : ViewModelBase
{
    public AboutViewModel(PersistencePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        DataDirectory = paths.DataDirectory;
        RepositoryUri = new Uri(AppInfo.RepositoryUrl, UriKind.Absolute);
        LicenseUri = new Uri(AppInfo.LicenseUrl, UriKind.Absolute);
        DiagnosticText = string.Join(
            Environment.NewLine,
            $"{AppInfo.ProductName} {Version}",
            $"Build configuration: {BuildConfiguration}",
            $".NET: {DotNetVersion}",
            $"Avalonia: {AvaloniaVersion}",
            $"OS: {OperatingSystem}",
            $"Data folder: {DataDirectory}");
    }

    /// <summary>Semantic version read from the assembly, defined once in Directory.Build.props.</summary>
    public string Version => AppInfo.Version;

    /// <summary>Debug or Release, decided at compile time.</summary>
    public string BuildConfiguration { get; } =
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    /// <summary>The .NET runtime the application is currently running on.</summary>
    public string DotNetVersion { get; } = RuntimeInformation.FrameworkDescription;

    /// <summary>The Avalonia UI version the application was built against.</summary>
    public string AvaloniaVersion { get; } = ReadAvaloniaVersion();

    /// <summary>The operating system description reported by the runtime.</summary>
    public string OperatingSystem { get; } = RuntimeInformation.OSDescription;

    /// <summary>Absolute path of the folder holding <c>settings.json</c>, channels and categories.</summary>
    public string DataDirectory { get; }

    /// <summary>The public project page, defined once in <see cref="AppInfo.RepositoryUrl"/>.</summary>
    public Uri RepositoryUri { get; }

    /// <summary>The public license file, defined once in <see cref="AppInfo.LicenseUrl"/>.</summary>
    public Uri LicenseUri { get; }

    /// <summary>Plain-text diagnostic block; contains no secrets and no API key.</summary>
    public string DiagnosticText { get; }

    private static string ReadAvaloniaVersion() =>
        typeof(Application).Assembly.GetName().Version?.ToString(3) ?? "unknown";
}
