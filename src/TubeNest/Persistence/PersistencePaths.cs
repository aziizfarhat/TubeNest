namespace TubeNest.Persistence;

/// <summary>Absolute locations of the files TubeNest persists in the data folder.</summary>
public sealed record PersistencePaths(string DataDirectory)
{
    public const string SettingsFileName = "settings.json";
    public const string ChannelsFileName = "channels.json";
    public const string CategoriesFileName = "categories.json";
    public const string SecretsFileName = "secrets.json";
    public const string BackupsFolderName = "backups";

    /// <summary>Folder used by early builds before the plural name was standardized.</summary>
    public const string LegacyBackupsFolderName = "backup";

    public string SettingsFile => Path.Combine(DataDirectory, SettingsFileName);

    public string ChannelsFile => Path.Combine(DataDirectory, ChannelsFileName);

    public string CategoriesFile => Path.Combine(DataDirectory, CategoriesFileName);

    /// <summary>Separate from <c>settings.json</c> so the API key is never exported with preferences.</summary>
    public string SecretsFile => Path.Combine(DataDirectory, SecretsFileName);

    /// <summary>Automatic pre-import backups, kept outside every exported archive.</summary>
    public string BackupsDirectory => Path.Combine(DataDirectory, BackupsFolderName);

    /// <summary>The folder for the current build flavour (development builds use their own folder).</summary>
    public static PersistencePaths CreateDefault(bool isDevelopment) =>
        new(AppDataPaths.ResolveRoot(isDevelopment));
}
