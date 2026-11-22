using Avalonia;
using Avalonia.Styling;

namespace TubeNest.Services.Themes;

/// <summary>Applies theme variants to the running Avalonia application.</summary>
public sealed class AvaloniaThemeApplier : IThemeApplier
{
    public void ApplyVariant(ThemeVariant variant)
    {
        // Safe to call before the application exists (for example from unit tests):
        // the requested variant is simply ignored in that case.
        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = variant;
        }
    }
}
