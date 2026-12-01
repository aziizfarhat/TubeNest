using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Notifications;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>Shared factories so each test only states what it actually cares about.</summary>
internal static class TestData
{
    /// <summary>The real embedded catalogs (English and French).</summary>
    public static LocalizationService CreateLocalization() =>
        new(LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly));

    /// <summary>An accent service backed by a recorder, for view-model tests.</summary>
    public static AccentService CreateAccent() => new(new RecordingAccentApplier());

    public static CategoryCatalog CreateCatalog() => new(BuiltInCategories.Create());

    public static ChannelLibrary CreateLibrary(params Channel[] channels)
    {
        var library = new ChannelLibrary();
        library.Replace(channels);
        return library;
    }

    public static Channel CreateChannel(
        string name,
        string? categoryId = null,
        bool favorite = false,
        int sortOrder = 0,
        string? handle = null,
        string? description = null,
        string? notes = null,
        DateTimeOffset? dateAdded = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Handle = handle ?? "@" + new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(),
        Url = "https://www.youtube.com/@channel",
        CategoryId = categoryId,
        IsFavorite = favorite,
        SortOrder = sortOrder,
        Description = description,
        CustomNotes = notes,
        DateAdded = dateAdded ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
    };

    public static MainWindowViewModel CreateViewModel(
        ChannelLibrary? library = null,
        CategoryCatalog? catalog = null,
        ILocalizationService? localization = null,
        bool isDevelopmentSeed = false,
        ISettingsService? settings = null,
        ChannelManager? channelManager = null,
        IAvatarImageProvider? avatars = null,
        INotificationScheduler? notificationScheduler = null) =>
        new(
            library ?? CreateLibrary(),
            catalog ?? CreateCatalog(),
            localization ?? CreateLocalization(),
            settings ?? new RecordingSettingsService(),
            isDevelopmentSeed,
            channelManager,
            avatars,
            notificationScheduler);
}
