using Avalonia.Media;
using TubeNest.Services.Categories;

namespace TubeNest.ViewModels;

/// <summary>
/// Turns the platform-neutral <c>#RRGGBB</c> colors stored in <c>categories.json</c> into
/// Avalonia brushes. Icons are resolved by <c>AppIcon</c> from the catalog, not here.
/// </summary>
public static class CategoryVisuals
{
    public static IBrush? GetBrush(string? color)
    {
        var normalized = CategoryColors.Normalize(color);
        return normalized is null ? null : new SolidColorBrush(Color.Parse(normalized));
    }
}
