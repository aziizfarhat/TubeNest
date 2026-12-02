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

    public string? CategorySort { get; set; }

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
            CategorySort = settings.CategorySort.ToString(),
        };
    }

    /// <summary>
    /// Applies the archive values on top of <paramref name="current"/>. Invalid or missing values
    /// keep the current preference. View and sort are only replaced when requested. Invalid values
    /// are also recorded as warnings so the preview and final report explain the fallback.
    /// </summary>
    public AppSettings ApplyTo(
        AppSettings current,
        bool includeViewAndSort,
        ICollection<LibraryArchiveWarning>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(current);

        var theme = ReadEnum(Theme, current.Theme, "theme", warnings);
        var accent = current.AccentColor;

        if (!string.IsNullOrWhiteSpace(AccentColor))
        {
            if (AccentColorParser.TryParse(AccentColor, out var parsed))
            {
                accent = AccentColorParser.ToHex(parsed);
            }
            else
            {
                warnings?.Add(new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.InvalidAppearance,
                    "accent"));
            }
        }

        if (!includeViewAndSort)
        {
            return current with { Theme = theme, AccentColor = accent };
        }

        return current with
        {
            Theme = theme,
            AccentColor = accent,
            DefaultView = ReadEnum(DefaultView, current.DefaultView, "defaultView", warnings),
            CardSize = ReadEnum(CardSize, current.CardSize, "cardSize", warnings),
            SortOption = ReadEnum(SortOption, current.SortOption, "sortOption", warnings),
            CategorySort = ReadEnum(CategorySort, current.CategorySort, "categorySort", warnings),
        };
    }

    private static TEnum ReadEnum<TEnum>(
        string? value,
        TEnum fallback,
        string fieldName,
        ICollection<LibraryArchiveWarning>? warnings)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        if (Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        warnings?.Add(new LibraryArchiveWarning(
            LibraryArchiveWarningCode.InvalidAppearance,
            fieldName));
        return fallback;
    }
}
