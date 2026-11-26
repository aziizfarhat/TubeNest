using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Views;

namespace TubeNest;

public partial class App : Application
{
    private ServiceProvider? _services;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = CompositionRoot.Build();
            desktop.MainWindow = _services.GetRequiredService<MainWindow>();
            desktop.Exit += OnExit;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_services is null)
        {
            return;
        }

        FlushPendingWrites(_services);
        _services.Dispose();
        _services = null;
    }

    /// <summary>
    /// Waits for the queued preference writes before the process ends. This is shutdown, so
    /// blocking briefly is preferable to losing the last change.
    /// </summary>
    private static void FlushPendingWrites(IServiceProvider services)
    {
        try
        {
            services.GetRequiredService<ISettingsService>().FlushAsync().GetAwaiter().GetResult();
            services.GetRequiredService<ChannelLibraryPersistence>().FlushAsync().GetAwaiter().GetResult();
            services.GetRequiredService<CategoryManager>().FlushAsync().GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The last write failed; there is no UI left to report it to.
        }
    }
}
