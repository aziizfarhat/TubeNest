using Avalonia.Media;
using TubeNest.Services.Categories;

namespace TubeNest.ViewModels;

/// <summary>
/// Turns the platform-neutral icon keys and <c>#RRGGBB</c> colors stored in
/// <c>categories.json</c> into Avalonia visuals. Parsed geometries are cached because the
/// sidebar is rebuilt whenever a category changes.
/// </summary>
public static class CategoryVisuals
{
    private static readonly Dictionary<string, Geometry> GeometryCache = new(StringComparer.Ordinal);

    public static Geometry? GetGeometry(string? iconKey)
    {
        var definition = CategoryIcons.Find(iconKey);
        if (definition is null)
        {
            return null;
        }

        if (GeometryCache.TryGetValue(definition.Key, out var cached))
        {
            return cached;
        }

        try
        {
            var geometry = Geometry.Parse(definition.PathData);
            GeometryCache[definition.Key] = geometry;
            return geometry;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            // Geometry parsing needs a platform render interface. Unit tests that do not host
            // Avalonia still build view models, so an icon simply stays invisible there.
            return null;
        }
    }

    public static IBrush? GetBrush(string? color)
    {
        var normalized = CategoryColors.Normalize(color);
        return normalized is null ? null : new SolidColorBrush(Color.Parse(normalized));
    }
}
