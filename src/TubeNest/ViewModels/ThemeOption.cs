using TubeNest.Services.Localization;
using TubeNest.Services.Themes;

namespace TubeNest.ViewModels;

/// <summary>A selectable theme with a localized label.</summary>
public sealed class ThemeOption
{
    public ThemeOption(AppTheme theme, LocalizedString label)
    {
        Theme = theme;
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }

    public AppTheme Theme { get; }

    /// <summary>Observable label, so the option text follows the active language.</summary>
    public LocalizedString Label { get; }

    public override string ToString() => Label.Value;
}
