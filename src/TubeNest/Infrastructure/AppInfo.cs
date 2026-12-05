using System.Reflection;

namespace TubeNest.Infrastructure;

/// <summary>Static facts about the application.</summary>
public static class AppInfo
{
    /// <summary>Product name used for folders and diagnostics (never shown as UI text).</summary>
    public const string ProductName = "TubeNest";

    /// <summary>The single source of the public repository URL, used by the About window.</summary>
    public const string RepositoryUrl = "https://github.com/aziizfarhat/TubeNest";

    /// <summary>The canonical public URL of the license file shown by the About window.</summary>
    public const string LicenseUrl = RepositoryUrl + "/blob/main/LICENSE";

    /// <summary>Semantic version without build metadata, for example <c>1.2.3</c>.</summary>
    public static string Version { get; } = ReadVersion();

    /// <summary>Version as shown in the sidebar, for example <c>v1.2.3</c>.</summary>
    public static string DisplayVersion { get; } = "v" + Version;

    private static string ReadVersion()
    {
        var assembly = typeof(AppInfo).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informational))
        {
            return assembly.GetName().Version?.ToString(3) ?? "unknown";
        }

        var metadataSeparator = informational.IndexOf('+');
        return metadataSeparator >= 0 ? informational[..metadataSeparator] : informational;
    }
}
