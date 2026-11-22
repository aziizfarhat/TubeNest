using Avalonia.Styling;

namespace TubeNest.Services.Themes;

/// <summary>
/// Maps the user's theme choice to an Avalonia theme variant and applies it.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private readonly IThemeApplier _applier;

    public ThemeService(IThemeApplier applier)
    {
        _applier = applier ?? throw new ArgumentNullException(nameof(applier));
    }

    public AppTheme Current { get; private set; } = AppTheme.System;

    public event EventHandler? Changed;

    public void Apply(AppTheme theme)
    {
        if (!Enum.IsDefined(theme))
        {
            throw new ArgumentOutOfRangeException(nameof(theme), theme, "Unknown theme.");
        }

        Current = theme;
        _applier.ApplyVariant(ToVariant(theme));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Maps a theme choice to the Avalonia variant used by the resource dictionaries.</summary>
    public static ThemeVariant ToVariant(AppTheme theme) => theme switch
    {
        AppTheme.Light => ThemeVariant.Light,
        AppTheme.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
