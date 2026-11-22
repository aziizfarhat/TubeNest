using Avalonia.Styling;

namespace TubeNest.Services.Themes;

/// <summary>
/// Applies a theme variant to the UI. Abstracted so <see cref="ThemeService"/>
/// can be tested without an <see cref="Avalonia.Application"/> instance.
/// </summary>
public interface IThemeApplier
{
    void ApplyVariant(ThemeVariant variant);
}
