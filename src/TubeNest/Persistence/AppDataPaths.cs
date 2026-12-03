namespace TubeNest.Persistence;

/// <summary>
/// Resolves the per-user data folder with cross-platform .NET APIs.
/// </summary>
/// <remarks>
/// <see cref="Environment.SpecialFolder.ApplicationData"/> maps to <c>%APPDATA%</c> on Windows,
/// <c>$XDG_CONFIG_HOME</c> (or <c>~/.config</c>) on Linux, and
/// <c>~/Library/Application Support</c> on macOS. Debug builds use a separate
/// <c>TubeNest-Dev</c> folder so development sample data can never reach the real profile.
/// <see cref="DataDirectoryEnvironmentVariable"/> overrides both folders when set; the publish
/// smoke test uses it to keep the owner's real profile untouched.
/// </remarks>
public static class AppDataPaths
{
    public const string ProductFolderName = "TubeNest";

    /// <summary>Folder used by Debug builds; never the same folder as a release install.</summary>
    public const string DevelopmentFolderName = "TubeNest-Dev";

    /// <summary>
    /// Optional override used by the publish smoke test and by portable installations. It is
    /// read only when explicitly set, so a normal launch always uses the operating-system folder.
    /// </summary>
    public const string DataDirectoryEnvironmentVariable = "TUBENEST_DATA_DIR";

    /// <summary>Absolute path of the data folder for the requested build flavour.</summary>
    public static string ResolveRoot(bool isDevelopment)
    {
        var explicitDirectory = Environment.GetEnvironmentVariable(DataDirectoryEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(explicitDirectory))
        {
            return Path.GetFullPath(explicitDirectory);
        }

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
