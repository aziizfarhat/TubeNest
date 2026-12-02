using Avalonia;
using System;
using TubeNest.Infrastructure;
using TubeNest.Persistence;

namespace TubeNest;

internal sealed class Program
{
    // Initialization code. Do not use any Avalonia, third-party APIs or
    // SynchronizationContext-reliant code before AppMain is called.
    [STAThread]
    public static void Main(string[] args)
    {
        // Install the crash log before Avalonia starts so a failure during startup is recorded.
        var paths = PersistencePaths.CreateDefault(CompositionRoot.UsesDevelopmentSeed);
        AppLog.Initialize(paths.DataDirectory, echoToStderr: IsDebugBuild);
        AppLog.InstallGlobalHandlers();

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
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
