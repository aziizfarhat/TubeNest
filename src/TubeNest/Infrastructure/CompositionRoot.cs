using Microsoft.Extensions.DependencyInjection;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Notifications;
using TubeNest.Services.Platform;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Infrastructure;

/// <summary>
/// The single composition root. All concrete services are created here and nowhere else.
/// </summary>
public static class CompositionRoot
{
    /// <summary>Builds the service provider and performs one-time startup wiring.</summary>
    /// <param name="options">Optional overrides, used by tests to keep the real profile untouched.</param>
    public static ServiceProvider Build(CompositionRootOptions? options = null)
    {
        options ??= new CompositionRootOptions();

        var paths = new PersistencePaths(
            options.DataDirectory ?? PersistencePaths.CreateDefault(UsesDevelopmentSeed).DataDirectory);
        var useSeedData = options.UseDevelopmentSeedData ?? UsesDevelopmentSeed;

        // Categories are resolved first: channel references must be repaired before any
        // persistence observes the library.
        var categoryStore = new CategoryStore(paths.CategoriesFile);
        var categoryBuild = CategoryCatalogFactory.Create(BuiltInCategories.Create(), categoryStore.Load());
        if (categoryBuild.Repaired)
        {
            categoryStore.Backup(CategoryCatalogFactory.InconsistentReason);
        }

        var loadReport = new StartupLoadReport
        {
            Categories = categoryStore.LastLoadStatus,
        };

        var services = new ServiceCollection();
        ConfigureServices(services, paths, useSeedData, categoryStore, categoryBuild.Catalog, loadReport);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        // The {loc:Tr} markup extension cannot use constructor injection, so the
        // localization service is published once, after the container is built.
        var localization = provider.GetRequiredService<ILocalizationService>();
        LocalizationHost.Initialize(localization);
        AppDirection.Initialize(localization);
        AppFontFallback.Initialize(localization);

        // Resolving these services runs the real startup loads and records their health.
        var channelStore = provider.GetRequiredService<IChannelStore>();
        var settingsStore = provider.GetRequiredService<ISettingsStore>();
        var settings = provider.GetRequiredService<ISettingsService>();
        var secretsStore = provider.GetRequiredService<ISecretsStore>();
        _ = secretsStore.Load();

        // Resolving the library runs the channel load, so its health is only known here.
        var library = provider.GetRequiredService<ChannelLibrary>();

        loadReport.Channels = channelStore.LastLoadStatus;
        loadReport.Settings = settingsStore.LastLoadStatus;
        loadReport.Secrets = secretsStore.LastLoadStatus;

        ApplyStartupSettings(
            settings.Current,
            localization,
            provider.GetRequiredService<IThemeService>(),
            provider.GetRequiredService<IAccentService>());

        // A channel whose category disappeared (for example after a hand-edited file) is
        // shown as Uncategorized instead of becoming invisible. The bad file stays available,
        // and a failed category load is left completely untouched.
        var catalog = provider.GetRequiredService<CategoryCatalog>();
        if (loadReport.Categories != StoreLoadStatus.Failed &&
            CategoryConsistency.ResetMissingReferences(library, catalog) > 0)
        {
            categoryStore.Backup(CategoryConsistency.InconsistentReferencesReason);
        }

        // Only now, after the initial library load, may collection changes reach the disk.
        // The initial load (including development sample data) is never written by itself, and
        // a failed load never activates persistence so its file cannot be overwritten.
        if (!loadReport.IsBlocked)
        {
            provider.GetRequiredService<ChannelLibraryPersistence>().Activate();
        }

        // Remove avatar files that no loaded channel references. The guard refuses to run after a
        // failed or recovered channels load, and the work stays off the UI thread after startup.
        var startupChannels = library.ToList();
        var avatars = provider.GetRequiredService<AvatarCache>();
        FireAndForget.Run(
            () => Task.Run(() => AvatarMaintenance.SweepAtStartup(channelStore, avatars, startupChannels)),
            "avatar-sweep-startup");

        return provider;
    }

    /// <summary>Registers services. Kept public so tests can reuse the registrations.</summary>
    public static void ConfigureServices(IServiceCollection services, PersistencePaths paths, bool useSeedData)
    {
        var categoryStore = new CategoryStore(paths.CategoriesFile);
        var build = CategoryCatalogFactory.Create(BuiltInCategories.Create(), categoryStore.Load());
        if (build.Repaired)
        {
            categoryStore.Backup(CategoryCatalogFactory.InconsistentReason);
        }

        ConfigureServices(services, paths, useSeedData, categoryStore, build.Catalog);
    }

    /// <summary>Registers services with an already resolved category catalog.</summary>
    public static void ConfigureServices(
        IServiceCollection services,
        PersistencePaths paths,
        bool useSeedData,
        ICategoryStore categoryStore,
        CategoryCatalog categoryCatalog,
        StartupLoadReport? loadReport = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(categoryStore);
        ArgumentNullException.ThrowIfNull(categoryCatalog);

        loadReport ??= new StartupLoadReport { Categories = categoryStore.LastLoadStatus };
        services.AddSingleton(loadReport);

        services.AddSingleton<ILocalizationService>(_ =>
            new LocalizationService(LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly)));

        services.AddSingleton<IThemeApplier, AvaloniaThemeApplier>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IAccentApplier, AvaloniaAccentApplier>();
        services.AddSingleton<IAccentService, AccentService>();
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();

        services.AddSingleton<ICategoryStore>(_ => categoryStore);
        services.AddSingleton(_ => categoryCatalog);

        services.AddSingleton<ISettingsStore>(_ => new SettingsStore(paths.SettingsFile));
        services.AddSingleton<SettingsService>();
        services.AddSingleton<ISettingsService>(provider => provider.GetRequiredService<SettingsService>());

        services.AddSingleton<IChannelStore>(_ => new ChannelStore(paths.ChannelsFile));
        services.AddSingleton(provider => ChannelLibraryFactory.Create(
            provider.GetRequiredService<IChannelStore>(),
            useSeedData));
        services.AddSingleton<ChannelLibraryPersistence>();

        services.AddSingleton(_ => new AvatarCache(paths.DataDirectory));
        services.AddSingleton<IAvatarImageProvider, AvaloniaAvatarImageProvider>();

        services.AddSingleton(provider => new ChannelManager(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<ChannelLibraryPersistence>(),
            provider.GetRequiredService<AvatarCache>(),
            provider.GetRequiredService<IYouTubeService>(),
            provider.GetRequiredService<IAvatarDownloader>()));

        services.AddSingleton(provider => new CategoryManager(
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<ICategoryStore>(),
            provider.GetRequiredService<ChannelLibraryPersistence>(),
            provider.GetRequiredService<ILocalizationService>().AvailableLanguages.Select(info => info.Code)));

        services.AddSingleton<PersistenceStatusMonitor>();

        // Reserved for the YouTube integration. Intentionally separate from settings so an
        // API key is never mixed with exported preferences.
        services.AddSingleton<ISecretsStore>(_ => new SecretsStore(paths.SecretsFile));

        // One shared HttpClient for the YouTube API and remote avatars. Per-request linked
        // cancellation tokens enforce the timeouts, so the client itself has no timeout.
        services.AddSingleton(_ => new HttpClient
        {
            BaseAddress = new Uri("https://www.googleapis.com/youtube/v3/"),
            Timeout = Timeout.InfiniteTimeSpan,
        });
        services.AddSingleton<Func<HttpClient>>(provider =>
            () => provider.GetRequiredService<HttpClient>());

        services.AddSingleton<IYouTubeService>(provider => new YouTubeService(
            provider.GetRequiredService<Func<HttpClient>>(),
            provider.GetRequiredService<ISecretsStore>()));

        services.AddSingleton<IAvatarDownloader>(provider => new RemoteAvatarDownloader(
            provider.GetRequiredService<AvatarCache>(),
            provider.GetRequiredService<Func<HttpClient>>()));

        // Library archive: export, validated import, automatic backups and rollback.
        services.AddSingleton<LibraryArchiveReader>();
        services.AddSingleton(provider => new LibraryArchiveExporter(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<AvatarCache>(),
            provider.GetRequiredService<ISettingsService>()));
        services.AddSingleton(provider => new LibraryImportPlanner(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<ISettingsService>()));
        services.AddSingleton(provider => new LibraryBackupService(
            provider.GetRequiredService<PersistencePaths>(),
            provider.GetRequiredService<LibraryArchiveExporter>()));
        services.AddSingleton(provider => new LibraryImportApplier(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<IChannelStore>(),
            provider.GetRequiredService<ICategoryStore>(),
            provider.GetRequiredService<ISettingsService>(),
            provider.GetRequiredService<ISettingsStore>(),
            provider.GetRequiredService<IThemeService>(),
            provider.GetRequiredService<IAccentService>(),
            provider.GetRequiredService<AvatarCache>(),
            provider.GetRequiredService<LibraryBackupService>(),
            provider.GetRequiredService<ChannelLibraryPersistence>(),
            provider.GetRequiredService<IUiDispatcher>(),
            provider.GetRequiredService<PersistencePaths>()));
        services.AddSingleton<LibraryTransferService>();

        services.AddSingleton(paths);
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<SettingsViewModel>();

        services.AddSingleton<INotificationScheduler>(SystemNotificationScheduler.Instance);

        services.AddSingleton(provider => new MainWindowViewModel(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<ILocalizationService>(),
            provider.GetRequiredService<ISettingsService>(),
            isDevelopmentSeed: useSeedData,
            channelManager: provider.GetRequiredService<ChannelManager>(),
            avatars: provider.GetRequiredService<IAvatarImageProvider>(),
            notificationScheduler: provider.GetRequiredService<INotificationScheduler>(),
            persistenceStatus: provider.GetRequiredService<PersistenceStatusMonitor>(),
            startupLoad: provider.GetRequiredService<StartupLoadReport>()));

        services.AddSingleton<MainWindow>();
    }

    /// <summary>Restores the language, theme and accent chosen during the previous session.</summary>
    private static void ApplyStartupSettings(
        AppSettings settings,
        ILocalizationService localization,
        IThemeService theme,
        IAccentService accent)
    {
        var language = localization.ResolveLanguageCode(settings.Language);

        // An unknown language (for example from a hand-edited file) keeps the service's
        // English fallback instead of failing startup.
        if (language is not null)
        {
            localization.SetLanguage(language);
        }

        theme.Apply(Enum.IsDefined(settings.Theme) ? settings.Theme : AppTheme.System);
        accent.Apply(settings.AccentColor);
    }

    /// <summary>True only in Debug builds, where fictional sample channels are loaded.</summary>
    public static bool UsesDevelopmentSeed
    {
        get
        {
#if DEBUG
            return true;
#else
            return false;
#endif
        }
    }
}
