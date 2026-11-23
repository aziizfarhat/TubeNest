using Microsoft.Extensions.DependencyInjection;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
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
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        // The {loc:Tr} markup extension cannot use constructor injection, so the
        // localization service is published once, after the container is built.
        LocalizationHost.Initialize(provider.GetRequiredService<ILocalizationService>());
        provider.GetRequiredService<IThemeService>().Apply(AppTheme.System);

        return provider;
    }

    /// <summary>Registers services. Kept public so tests can reuse the registrations.</summary>
    public static void ConfigureServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ILocalizationService>(_ =>
            new LocalizationService(LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly)));

        services.AddSingleton<IThemeApplier, AvaloniaThemeApplier>();
        services.AddSingleton<IThemeService, ThemeService>();

        services.AddSingleton(_ => new CategoryCatalog(BuiltInCategories.Create()));

        services.AddSingleton(_ =>
        {
            var library = new ChannelLibrary();

#if DEBUG
            // Development-only sample data. Release builds always start with an empty library
            // until channel persistence (Phase 3) and channel creation (Phase 5) exist.
            library.Replace(DevSeedData.CreateChannels());
#endif

            return library;
        });

        services.AddSingleton<SettingsViewModel>();

        services.AddSingleton(provider => new MainWindowViewModel(
            provider.GetRequiredService<ChannelLibrary>(),
            provider.GetRequiredService<CategoryCatalog>(),
            provider.GetRequiredService<ILocalizationService>(),
            isDevelopmentSeed: UsesDevelopmentSeed));

        services.AddSingleton<MainWindow>();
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
