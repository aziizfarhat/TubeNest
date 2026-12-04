using Avalonia.Media;
using TubeNest.Services.Icons;

namespace TubeNest.Helpers;

/// <summary>Parses catalog paths once and shares the cached geometry between every control.</summary>
public static class IconGeometryCache
{
    private static readonly Dictionary<string, Geometry> Cache = new(StringComparer.Ordinal);
    private static readonly object Gate = new();

    public static Geometry? Get(string? key)
    {
        var info = AppIcons.Find(key);
        if (info is null || string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            try
            {
                var geometry = Geometry.Parse(info.Value.PathData);
                Cache[key] = geometry;
                return geometry;
            }
            catch (FormatException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                // Geometry parsing needs a platform render interface. View-model-only tests do
                // not host Avalonia, so the icon simply stays invisible there.
                return null;
            }
        }
    }
}
