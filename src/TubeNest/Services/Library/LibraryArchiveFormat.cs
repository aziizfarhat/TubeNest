using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Themes;

namespace TubeNest.Services.Library;

/// <summary>Names and versions that define a TubeNest library archive.</summary>
public static class LibraryArchiveFormat
{
    /// <summary>Identifies the archive as a TubeNest library, not an arbitrary ZIP.</summary>
    public const string Name = "tubenest-library";

    /// <summary>Current archive layout version. Older archives are migrated, newer ones rejected.</summary>
    public const int CurrentVersion = 1;

    public const string ManifestEntry = "manifest.json";
    public const string ChannelsEntry = "channels.json";
    public const string CategoriesEntry = "categories.json";
    public const string SettingsEntry = "settings.json";
    public const string AvatarsFolder = "avatars";
    public const string SecretsEntry = "secrets.json";
    public const string Extension = ".zip";
    public const string FileNamePrefix = "tubenest-library";
    public const string BackupFileNamePrefix = "tubenest-backup";
}

/// <summary>Machine-readable facts about one archive, stored as <c>manifest.json</c>.</summary>
public sealed class LibraryArchiveManifest
{
    public string Format { get; set; } = LibraryArchiveFormat.Name;

    public int FormatVersion { get; set; } = LibraryArchiveFormat.CurrentVersion;

    public int ChannelsSchemaVersion { get; set; } = ChannelStore.CurrentSchemaVersion;

    public int CategoriesSchemaVersion { get; set; } = CategoryStore.CurrentSchemaVersion;

    public int SettingsSchemaVersion { get; set; } = LibraryArchiveSettingsDocument.CurrentSchemaVersion;

    public string AppVersion { get; set; } = string.Empty;

    public DateTimeOffset ExportedAt { get; set; } = DateTimeOffset.UtcNow;

    public int ChannelCount { get; set; }

    public int CategoryCount { get; set; }

    public int CustomCategoryCount { get; set; }

    public int AvatarCount { get; set; }
}

/// <summary>
/// The portable subset of <c>settings.json</c>: appearance, view and sort only. The language is
/// deliberately excluded because it belongs to the machine, and no credential is ever stored here.
/// </summary>
public sealed class LibraryArchiveSettingsDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string? Theme { get; set; }

    public string? AccentColor { get; set; }

    public string? DefaultView { get; set; }

    public string? CardSize { get; set; }

    public string? SortOption { get; set; }

    public static LibraryArchiveSettingsDocument From(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new LibraryArchiveSettingsDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Theme = settings.Theme.ToString(),
            AccentColor = settings.AccentColor,
            DefaultView = settings.DefaultView.ToString(),
            CardSize = settings.CardSize.ToString(),
            SortOption = settings.SortOption.ToString(),
        };
    }

    /// <summary>
    /// Applies the archive values on top of <paramref name="current"/>. Invalid or missing values
    /// keep the current preference. View and sort are only replaced when requested.
    /// </summary>
    public AppSettings ApplyTo(AppSettings current, bool includeViewAndSort)
    {
        ArgumentNullException.ThrowIfNull(current);

        var theme = ParseEnum(Theme, current.Theme);
        var accent = AccentColorParser.TryParse(AccentColor, out var parsed)
            ? AccentColorParser.ToHex(parsed)
            : current.AccentColor;

        if (!includeViewAndSort)
        {
            return current with { Theme = theme, AccentColor = accent };
        }

        return current with
        {
            Theme = theme,
            AccentColor = accent,
            DefaultView = ParseEnum(DefaultView, current.DefaultView),
            CardSize = ParseEnum(CardSize, current.CardSize),
            SortOption = ParseEnum(SortOption, current.SortOption),
        };
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback)
        where TEnum : struct, Enum
    {
        return !string.IsNullOrWhiteSpace(value) &&
               Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) &&
               Enum.IsDefined(parsed)
            ? parsed
            : fallback;
    }
}
