namespace TubeNest.Services.Localization;

/// <summary>
/// Static access point used by the <c>{loc:Tr}</c> XAML markup extension, which cannot
/// receive constructor injection. The composition root initializes it exactly once.
/// </summary>
public static class LocalizationHost
{
    private static ILocalizationService? _current;

    public static ILocalizationService Current =>
        _current ?? throw new InvalidOperationException(
            "Localization has not been initialized. Call LocalizationHost.Initialize() from the composition root.");

    public static void Initialize(ILocalizationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _current = service;
    }
}
