using TubeNest.Services.Categories;

namespace TubeNest.Services.Icons;

/// <summary>The resolved path and RTL policy for any catalog icon.</summary>
public readonly record struct AppIconInfo(string PathData, bool MirrorInRtl);

/// <summary>
/// One lookup for the category catalog and the chrome catalog. Rendering controls resolve an
/// icon key here, so callers never repeat path data or direction decisions in a view.
/// </summary>
public static class AppIcons
{
    public static bool IsKnown(string? key) =>
        CategoryIcons.IsKnown(key) || UiIcons.IsKnown(key);

    public static AppIconInfo? Find(string? key)
    {
        var category = CategoryIcons.Find(key);
        if (category is not null)
        {
            return new AppIconInfo(category.PathData, category.MirrorInRtl);
        }

        var chrome = UiIcons.Find(key);
        return chrome is null ? null : new AppIconInfo(chrome.PathData, chrome.MirrorInRtl);
    }
}
