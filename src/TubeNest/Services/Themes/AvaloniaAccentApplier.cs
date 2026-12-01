using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace TubeNest.Services.Themes;

/// <summary>
/// Writes the accent tokens directly onto <see cref="Application.Resources"/> so every
/// <c>DynamicResource</c> reference updates immediately, then swaps the light/dark variants
/// whenever the effective theme changes.
/// </summary>
/// <remarks>
/// Direct application resources take precedence over the theme dictionary merged from
/// <c>Tokens.axaml</c>. The applier re-writes the same keys on <c>ActualThemeVariantChanged</c>,
/// which also covers the "System" choice following the operating system live.
/// </remarks>
public sealed class AvaloniaAccentApplier : IAccentApplier
{
    private readonly object _gate = new();
    private AccentPalette? _palette;
    private Application? _application;

    public void Apply(AccentPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);

        lock (_gate)
        {
            _palette = palette;
            if (Application.Current is not { } application)
            {
                // Safe before the application exists (unit tests): the palette is remembered
                // and applied as soon as the app is available again.
                return;
            }

            Attach(application);
            ApplyCurrentVariant(application, palette);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _palette = null;
            if (Application.Current is not { } application)
            {
                return;
            }

            Detach(application);
            foreach (var key in TokenKeys)
            {
                application.Resources.Remove(key);
            }
        }
    }

    private void Attach(Application application)
    {
        if (ReferenceEquals(_application, application))
        {
            return;
        }

        Detach(_application);
        _application = application;
        application.ActualThemeVariantChanged += OnActualThemeVariantChanged;
    }

    private void Detach(Application? application)
    {
        if (application is null)
        {
            return;
        }

        application.ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        if (ReferenceEquals(_application, application))
        {
            _application = null;
        }
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            if (_palette is not { } palette || Application.Current is not { } application)
            {
                return;
            }

            ApplyCurrentVariant(application, palette);
        }
    }

    private static void ApplyCurrentVariant(Application application, AccentPalette palette)
    {
        var dark = application.ActualThemeVariant == ThemeVariant.Dark;
        var values = dark
            ? new Dictionary<string, object>
            {
                ["AccentColor"] = palette.Accent,
                ["AccentBrush"] = new SolidColorBrush(palette.Accent),
                ["AccentHoverColor"] = palette.HoverDark,
                ["AccentHoverBrush"] = new SolidColorBrush(palette.HoverDark),
                ["AccentPressedColor"] = palette.PressedDark,
                ["AccentPressedBrush"] = new SolidColorBrush(palette.PressedDark),
                ["AccentSubtleColor"] = palette.SubtleDark,
                ["AccentSubtleBrush"] = new SolidColorBrush(palette.SubtleDark),
                ["OnAccentColor"] = palette.OnAccent,
                ["OnAccentBrush"] = new SolidColorBrush(palette.OnAccent),
            }
            : new Dictionary<string, object>
            {
                ["AccentColor"] = palette.Accent,
                ["AccentBrush"] = new SolidColorBrush(palette.Accent),
                ["AccentHoverColor"] = palette.HoverLight,
                ["AccentHoverBrush"] = new SolidColorBrush(palette.HoverLight),
                ["AccentPressedColor"] = palette.PressedLight,
                ["AccentPressedBrush"] = new SolidColorBrush(palette.PressedLight),
                ["AccentSubtleColor"] = palette.SubtleLight,
                ["AccentSubtleBrush"] = new SolidColorBrush(palette.SubtleLight),
                ["OnAccentColor"] = palette.OnAccent,
                ["OnAccentBrush"] = new SolidColorBrush(palette.OnAccent),
            };

        foreach (var (key, value) in values)
        {
            application.Resources[key] = value;
        }
    }

    private static readonly string[] TokenKeys =
    {
        "AccentColor",
        "AccentBrush",
        "AccentHoverColor",
        "AccentHoverBrush",
        "AccentPressedColor",
        "AccentPressedBrush",
        "AccentSubtleColor",
        "AccentSubtleBrush",
        "OnAccentColor",
        "OnAccentBrush",
    };
}
