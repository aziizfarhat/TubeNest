namespace TubeNest.Persistence;

/// <summary>
/// Resolves the per-user data folder with cross-platform .NET APIs.
/// </summary>
/// <remarks>
/// <see cref="Environment.SpecialFolder.ApplicationData"/> maps to <c>%APPDATA%</c> on Windows,
/// <c>$XDG_CONFIG_HOME</c> (or <c>~/.config</c>) on Linux, and
/// <c>~/Library/Application Support</c> on macOS. Debug builds use a separate
/// <c>TubeNest-Dev</c> folder so development sample data can never reach the real profile.
/// </remarks>
public static class AppDataPaths
{
    public const string ProductFolderName = "TubeNest";

    /// <summary>Folder used by Debug builds; never the same folder as a release install.</summary>
    public const string DevelopmentFolderName = "TubeNest-Dev";

    /// <summary>Absolute path of the data folder for the requested build flavour.</summary>
    public static string ResolveRoot(bool isDevelopment)
    {
        var baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            throw new InvalidOperationException(
                "The operating system did not provide an application data directory.");
        }

        return Path.Combine(baseDirectory, isDevelopment ? DevelopmentFolderName : ProductFolderName);
    }
}
