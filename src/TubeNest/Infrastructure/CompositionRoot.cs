using Microsoft.Extensions.DependencyInjection;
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

        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
