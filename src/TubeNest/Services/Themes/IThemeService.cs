namespace TubeNest.Services.Themes;

/// <summary>Controls the active application theme.</summary>
public interface IThemeService
{
    /// <summary>The theme selected by the user.</summary>
    AppTheme Current { get; }

    /// <summary>Applies <paramref name="theme"/> immediately.</summary>
    void Apply(AppTheme theme);

    /// <summary>Raised after the theme was applied.</summary>
    event EventHandler? Changed;
}
