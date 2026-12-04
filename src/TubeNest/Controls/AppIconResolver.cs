using Avalonia.Media;
using TubeNest.Helpers;
using TubeNest.Services.Icons;

namespace TubeNest.Controls;

/// <summary>
/// Resolves an icon key for the two catalog-backed controls. A non-empty key that is not in the
/// catalog is a programming error: it throws in debug builds (and therefore every test run) and
/// paints the visible <see cref="UiIcons.Missing"/> fallback in release builds, so a typo can
/// never ship as an invisible icon.
/// </summary>
internal static class AppIconResolver
{
    public static (Geometry? Geometry, bool MirrorInRtl) Resolve(string? key, string owner)
    {
        var info = AppIcons.Find(key);
        if (info is not null)
        {
            return (IconGeometryCache.Get(key), info.Value.MirrorInRtl);
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            return (null, false);
        }

#if DEBUG
        throw new InvalidOperationException(
            $"{owner} IconKey '{key}' is not in the icon catalog. Add it to UiIcons or CategoryIcons, " +
            "or use a key that exists.");
#else
        return (IconGeometryCache.Get(UiIcons.Missing), false);
#endif
    }
}
