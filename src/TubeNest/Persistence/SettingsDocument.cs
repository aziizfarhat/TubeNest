using TubeNest.Models;
using TubeNest.Services.Themes;

namespace TubeNest.Persistence;

/// <summary>On-disk shape of <c>settings.json</c>.</summary>
/// <remarks>
/// Stored as strings rather than raw enums so a hand-edited or future value is sanitized
/// per field instead of failing the whole document. No API key belongs here.
/// </remarks>
public sealed class SettingsDocument
{
    public int SchemaVersion { get; set; } = SettingsStore.CurrentSchemaVersion;

    public string? Language { get; set; }

    public string? Theme { get; set; }

    public string? AccentColor { get; set; }

    public string? DefaultView { get; set; }

    public string? CardSize { get; set; }

    public string? SortOption { get; set; }

    public string? CategorySort { get; set; }

    public static SettingsDocument From(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new SettingsDocument
        {
            SchemaVersion = SettingsStore.CurrentSchemaVersion,
            Language = settings.Language,
            Theme = settings.Theme.ToString(),
            AccentColor = settings.AccentColor,
            DefaultView = settings.DefaultView.ToString(),
            CardSize = settings.CardSize.ToString(),
            SortOption = settings.SortOption.ToString(),
            CategorySort = settings.CategorySort.ToString(),
        };
    }

    /// <summary>Maps stored values to settings, repairing anything invalid.</summary>
    public AppSettings ToSettings()
    {
        return new AppSettings
        {
            Language = string.IsNullOrWhiteSpace(Language) ? AppSettings.DefaultLanguage : Language.Trim(),
            Theme = ParseEnum(Theme, AppTheme.System),
            AccentColor = AccentColorParser.TryParse(AccentColor, out var accent)
                ? AccentColorParser.ToHex(accent)
                : null,
            DefaultView = ParseEnum(DefaultView, LibraryViewMode.Grid),
            CardSize = ParseEnum(CardSize, Models.CardSize.Medium),
            SortOption = ParseEnum(SortOption, ChannelSortOption.Personalized),
            CategorySort = ParseEnum(CategorySort, CategorySortOption.Personalized),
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
