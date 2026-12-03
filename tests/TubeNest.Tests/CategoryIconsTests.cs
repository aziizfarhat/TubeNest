using Avalonia.Headless.XUnit;
using Avalonia.Media;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

/// <summary>
/// Guards the embedded vector catalog: every key must be unique and resolvable, and every path
/// must parse into a non-empty geometry inside the documented 24 × 24 box.
/// </summary>
public class CategoryIconsTests
{
    [AvaloniaFact]
    public void Every_icon_has_a_unique_key_and_a_parseable_path()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var icon in CategoryIcons.All)
        {
            Assert.True(keys.Add(icon.Key), $"Duplicate icon key '{icon.Key}'.");
            Assert.True(CategoryIcons.IsKnown(icon.Key), $"Icon '{icon.Key}' is not resolvable.");

            var geometry = Geometry.Parse(icon.PathData);

            Assert.True(
                geometry.Bounds.Width > 0 && geometry.Bounds.Height > 0,
                $"Icon '{icon.Key}' has an empty geometry.");
            Assert.True(
                geometry.Bounds.Right <= 24 && geometry.Bounds.Bottom <= 24,
                $"Icon '{icon.Key}' extends outside the 24 × 24 box.");
        }
    }
}
