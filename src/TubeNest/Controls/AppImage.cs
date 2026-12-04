using Avalonia.Controls;

namespace TubeNest.Controls;

/// <summary>
/// An image that keeps its orientation in right-to-left layouts. Avatars and brand marks are
/// not reading-direction content; the framework mirror is cancelled for them explicitly.
/// </summary>
public class AppImage : Image
{
    protected override bool BypassFlowDirectionPolicies => true;
}
