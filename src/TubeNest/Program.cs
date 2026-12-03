using Avalonia;
using System;
using TubeNest.Infrastructure;
using TubeNest.Persistence;

namespace TubeNest;

internal sealed class Program
{
    /// <summary>
    /// True when another process owns the data folder. The shell then shows a localized notice
    /// instead of opening a second library window.
    /// </summary>
    internal static bool IsSecondInstance { get; private set; }

    // Initialization code. Do not use any Avalonia, third-party APIs or
    // SynchronizationContext-reliant code before AppMain is called.
    [STAThread]
    public static void Main(string[] args)
    {
        // Install the crash log before Avalonia starts so a failure during startup is recorded.
        var paths = PersistencePaths.CreateDefault(CompositionRoot.UsesDevelopmentSeed);
        AppLog.Initialize(paths.DataDirectory, echoToStderr: IsDebugBuild);
        AppLog.InstallGlobalHandlers();

        if (!SingleInstanceGuard.TryAcquire(paths.DataDirectory, out var guard))
        {
            IsSecondInstance = true;
            AppLog.Write("startup", "Another instance already owns the data folder.");
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            return;
        }

        using (guard)
        {
            // One line per launch makes a successful start visible to the publish smoke test.
            AppLog.Write(
                "startup",
                $"{AppInfo.ProductName} {AppInfo.Version} starting (PID {Environment.ProcessId}).");
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
    }

    // Avalonia configuration, also used by the visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

    private static bool IsDebugBuild =>
#if DEBUG
        true;
#else
        false;
#endif
}
