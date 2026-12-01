using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

/// <summary>
/// Proves that the accent is published through the same resource keys the styles consume, in
/// both variants, and that resetting restores the values shipped in <c>Tokens.axaml</c>.
/// </summary>
public class AccentApplierTests
{
    [AvaloniaFact]
    public void Applied_accent_overrides_tokens_and_follows_theme_changes()
    {
        var application = Application.Current!;
        var service = new AccentService(new AvaloniaAccentApplier());
        var palette = AccentPalette.Create(Color.Parse("#2563EB"));

        try
        {
            application.RequestedThemeVariant = ThemeVariant.Light;
            Dispatcher.UIThread.RunJobs();

            service.Apply("#2563EB");

            AssertBrush(application, "AccentBrush", ThemeVariant.Light, palette.Accent);
            AssertBrush(application, "AccentHoverBrush", ThemeVariant.Light, palette.HoverLight);
            AssertBrush(application, "OnAccentBrush", ThemeVariant.Light, palette.OnAccent);

            application.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();

            AssertBrush(application, "AccentBrush", ThemeVariant.Dark, palette.Accent);
            AssertBrush(application, "AccentHoverBrush", ThemeVariant.Dark, palette.HoverDark);
            AssertBrush(application, "AccentSubtleBrush", ThemeVariant.Dark, palette.SubtleDark);
        }
        finally
        {
            service.Apply(null);
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Reset_restores_the_theme_default_accent()
    {
        var application = Application.Current!;
        var service = new AccentService(new AvaloniaAccentApplier());

        try
        {
            application.RequestedThemeVariant = ThemeVariant.Light;
            Dispatcher.UIThread.RunJobs();

            service.Apply("#16A34A");
            AssertBrush(application, "AccentBrush", ThemeVariant.Light, Color.Parse("#16A34A"));

            service.Apply(null);

            AssertBrush(application, "AccentBrush", ThemeVariant.Light, Color.Parse("#6C5CE7"));
        }
        finally
        {
            service.Apply(null);
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AssertBrush(Application application, string key, ThemeVariant variant, Color expected)
    {
        Assert.True(application.TryGetResource(key, variant, out var resource), $"Missing resource '{key}'.");
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(resource);
        Assert.Equal(expected, brush.Color);
    }
}