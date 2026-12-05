using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Helpers;
using TubeNest.Infrastructure;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest;

public partial class App : Application
{
    private ServiceProvider? _services;
    private bool _errorDialogVisible;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (Program.IsSecondInstance)
            {
                // A second process must not touch the profile. It only shows a localized notice.
                InitializeStartupLocalization();
                desktop.MainWindow = new SecondInstanceWindow();
                base.OnFrameworkInitializationCompleted();
                return;
            }

            Dispatcher.UIThread.UnhandledException += OnDispatcherUnhandledException;

            _services = CompositionRoot.Build();
            AppLog.Initialize(
                _services.GetRequiredService<PersistencePaths>().DataDirectory,
                echoToStderr: IsDebugBuild);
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

    private void OnDispatcherUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("ui-thread", e.Exception);

        // The shell can continue after most UI-thread exceptions. Marking the event handled
        // prevents Avalonia from terminating the process on the spot.
        e.Handled = true;
        ShowUnexpectedError(e.Exception);
    }

    /// <summary>
    /// Shows one friendly dialog per failure. Repeated exceptions while the dialog is open are
    /// logged but not stacked, and a failure to build the dialog must never re-enter the handler.
    /// </summary>
    private void ShowUnexpectedError(Exception exception)
    {
        if (_errorDialogVisible)
        {
            return;
        }

        var desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var owner = desktop?.MainWindow;
        var localization = _services?.GetService<ILocalizationService>();
        if (owner is null || localization is null)
        {
            return;
        }

        var dataDirectory = _services?.GetService<PersistencePaths>()?.DataDirectory
            ?? Path.GetDirectoryName(AppLog.FilePath ?? string.Empty)
            ?? string.Empty;

        if (string.IsNullOrWhiteSpace(dataDirectory))
        {
            return;
        }

        _errorDialogVisible = true;
        try
        {
            var viewModel = new UnexpectedErrorViewModel(localization, exception, dataDirectory);
            var window = new UnexpectedErrorWindow(viewModel);
            window.Closed += (_, _) => _errorDialogVisible = false;
            window.Show(owner);
        }
        catch (Exception dialogFailure) when (dialogFailure is InvalidOperationException
                                                   or ArgumentException
                                                   or IOException)
        {
            _errorDialogVisible = false;
            AppLog.Error("error-dialog", dialogFailure);
        }
    }

    /// <summary>
    /// Builds just enough localization for the second-instance notice. It reads no settings and
    /// no library, so the second process never touches the profile.
    /// </summary>
    private static void InitializeStartupLocalization()
    {
        var localization = new LocalizationService(
            LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly));

        var preferred = CultureInfo.CurrentUICulture.Name;
        var resolved = localization.ResolveLanguageCode(preferred)
            ?? localization.ResolveLanguageCode(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        if (resolved is not null)
        {
            localization.SetLanguage(resolved);
        }

        LocalizationHost.Initialize(localization);
        AppDirection.Initialize(localization);
        AppFontFallback.Initialize(localization);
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
            AppLog.Error("shutdown-flush", exception);
        }
    }

    private static bool IsDebugBuild =>
#if DEBUG
        true;
#else
        false;
#endif
}
