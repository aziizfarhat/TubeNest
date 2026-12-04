using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Controls;
using TubeNest.Services.Icons;

namespace TubeNest.Tests;

/// <summary>
/// Proves the catalog policy reaches the render transforms: a media play glyph stays
/// unmirrored in Arabic, while a horizontal chevron follows the reading direction.
/// </summary>
public class IconMirroringTests
{
    [AvaloniaFact]
    public void The_play_icon_stays_unmirrored_and_a_chevron_mirrors_in_rtl()
    {
        var play = new AppIcon { IconKey = UiIcons.OpenPlay, Width = 13, Height = 13 };
        var chevron = new AppIcon { IconKey = UiIcons.ChevronRight, Width = 14, Height = 14 };
        var window = new Window
        {
            Width = 160,
            Height = 100,
            Content = new StackPanel { Children = { play, chevron } },
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(IsEffectivelyMirrored(play));
        Assert.False(IsEffectivelyMirrored(chevron));

        window.FlowDirection = FlowDirection.RightToLeft;
        Dispatcher.UIThread.RunJobs();

        Assert.False(IsEffectivelyMirrored(play));
        Assert.True(IsEffectivelyMirrored(chevron));

        window.FlowDirection = FlowDirection.LeftToRight;
        Dispatcher.UIThread.RunJobs();

        Assert.False(IsEffectivelyMirrored(play));
        Assert.False(IsEffectivelyMirrored(chevron));

        window.Close();
    }

    [AvaloniaFact]
    public void A_brand_image_is_not_mirrored_in_rtl()
    {
        var image = new AppImage { Width = 18, Height = 18 };
        var window = new Window
        {
            Width = 80,
            Height = 80,
            FlowDirection = FlowDirection.RightToLeft,
            Content = image,
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(IsEffectivelyMirrored(image));

        window.Close();
    }

    private static bool IsEffectivelyMirrored(Visual visual) =>
        visual.GetSelfAndVisualAncestors().Count(ancestor => ancestor.HasMirrorTransform) % 2 == 1;
}
