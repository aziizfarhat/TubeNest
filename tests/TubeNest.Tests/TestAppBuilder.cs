using Avalonia;
using Avalonia.Headless;
using TubeNest;
using TubeNest.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace TubeNest.Tests;

/// <summary>
/// Headless Avalonia host used by <c>[AvaloniaFact]</c> tests. It boots the real
/// <see cref="App"/> so styles, resources and the localization markup extension are
/// exercised exactly as in the running application.
/// </summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions())
        .WithInterFont();
}
