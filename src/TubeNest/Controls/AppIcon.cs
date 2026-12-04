using Avalonia;
using Avalonia.Controls;
using TubeNest.Helpers;
using TubeNest.Services.Icons;

namespace TubeNest.Controls;

/// <summary>
/// A PathIcon that resolves its geometry and right-to-left policy from the icon catalog.
/// <see cref="MirrorInRtl"/> defaults to false; only reading-direction glyphs opt in, and the
/// framework's mirror transform is bypassed for the rest.
/// </summary>
public class AppIcon : PathIcon
{
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<AppIcon, string?>(nameof(IconKey));

    public static readonly StyledProperty<bool> MirrorInRtlProperty =
        AvaloniaProperty.Register<AppIcon, bool>(nameof(MirrorInRtl));

    static AppIcon()
    {
        IconKeyProperty.Changed.AddClassHandler<AppIcon>((icon, _) => icon.ApplyIcon());
        MirrorInRtlProperty.Changed.AddClassHandler<AppIcon>((icon, _) => icon.InvalidateMirrorTransform());
    }

    /// <summary>Key in the category or chrome catalog.</summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>True only for glyphs whose orientation changes with the reading direction.</summary>
    public bool MirrorInRtl
    {
        get => GetValue(MirrorInRtlProperty);
        set => SetValue(MirrorInRtlProperty, value);
    }

    /// <summary>
    /// Reuse the Fluent <see cref="PathIcon"/> control theme. Avalonia matches control themes by
    /// exact style key, so a subclass without this override gets no template and renders nothing.
    /// </summary>
    protected override Type StyleKeyOverride => typeof(PathIcon);

    protected override bool BypassFlowDirectionPolicies => !MirrorInRtl;

    private void ApplyIcon()
    {
        var (geometry, mirrorInRtl) = AppIconResolver.Resolve(IconKey, GetType().Name);
        Data = geometry;
        SetCurrentValue(MirrorInRtlProperty, mirrorInRtl);
    }
}
