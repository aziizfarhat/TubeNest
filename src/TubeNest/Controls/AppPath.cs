using Avalonia;
using TubeNest.Helpers;
using TubeNest.Services.Icons;

namespace TubeNest.Controls;

/// <summary>
/// The <see cref="Path"/> equivalent of <see cref="AppIcon"/>, for icons that need Fill/Stroke
/// (the favorite star) or live in a control template (the window caption buttons).
/// </summary>
public class AppPath : Avalonia.Controls.Shapes.Path
{
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<AppPath, string?>(nameof(IconKey));

    public static readonly StyledProperty<bool> MirrorInRtlProperty =
        AvaloniaProperty.Register<AppPath, bool>(nameof(MirrorInRtl));

    static AppPath()
    {
        IconKeyProperty.Changed.AddClassHandler<AppPath>((path, _) => path.ApplyIcon());
        MirrorInRtlProperty.Changed.AddClassHandler<AppPath>((path, _) => path.InvalidateMirrorTransform());
    }

    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    public bool MirrorInRtl
    {
        get => GetValue(MirrorInRtlProperty);
        set => SetValue(MirrorInRtlProperty, value);
    }

    protected override bool BypassFlowDirectionPolicies => !MirrorInRtl;

    private void ApplyIcon()
    {
        var info = AppIcons.Find(IconKey);
        Data = info is null ? null : IconGeometryCache.Get(IconKey);
        SetCurrentValue(MirrorInRtlProperty, info?.MirrorInRtl ?? false);
    }
}
