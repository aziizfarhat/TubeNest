using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using TubeNest.Controls;
using TubeNest.Services.Categories;
using TubeNest.Services.Icons;

namespace TubeNest.Tests;

/// <summary>
/// Guards the embedded icon catalog and its right-to-left policy. Every icon declares whether
/// it carries reading-direction meaning; every use in XAML must go through the catalog-backed
/// rendering controls so the policy is applied once, not per view.
/// </summary>
public class IconCatalogTests
{
    /// <summary>
    /// Category glyphs are illustrative concepts (play, clock, folder, star, magnifier...).
    /// None carries reading-direction meaning, so none mirrors in RTL.
    /// </summary>
    private static readonly string[] MirroredCategoryIcons = Array.Empty<string>();

    /// <summary>
    /// The only mirrored chrome icons: horizontal flow indicators. Media controls, brand marks,
    /// check marks, stars, Search/Close, clocks, grips, menu dots and folders never mirror.
    /// The refresh comparison chevron points from the current value to the new value, so it
    /// follows the reading direction. The category picker chevron points down and stays put.
    /// No external-link glyph exists; a future one mirrors only if it marks reading direction,
    /// not when it is a universal "open elsewhere" action.
    /// </summary>
    private static readonly string[] MirroredUiIcons =
    {
        UiIcons.ChevronRight,
    };

    [Fact]
    public void Every_category_icon_declares_the_documented_rtl_policy()
    {
        var expected = new HashSet<string>(MirroredCategoryIcons, StringComparer.Ordinal);

        foreach (var icon in CategoryIcons.All)
        {
            Assert.Equal(expected.Contains(icon.Key), icon.MirrorInRtl);
        }

        Assert.Equal(
            MirroredCategoryIcons.Order(StringComparer.Ordinal),
            CategoryIcons.All.Where(icon => icon.MirrorInRtl).Select(icon => icon.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_ui_icon_declares_the_documented_rtl_policy()
    {
        var expected = new HashSet<string>(MirroredUiIcons, StringComparer.Ordinal);

        foreach (var icon in UiIcons.All)
        {
            Assert.Equal(expected.Contains(icon.Key), icon.MirrorInRtl);
        }

        Assert.Equal(
            MirroredUiIcons.Order(StringComparer.Ordinal),
            UiIcons.All.Where(icon => icon.MirrorInRtl).Select(icon => icon.Key).Order(StringComparer.Ordinal));
    }

    [AvaloniaFact]
    public void The_globe_icon_exists_and_is_never_mirrored()
    {
        var icon = UiIcons.Find(UiIcons.Globe);

        Assert.NotNull(icon);
        Assert.Equal(UiIcons.Globe, icon!.Key);
        Assert.False(icon.MirrorInRtl);
        Assert.True(UiIcons.IsKnown(UiIcons.Globe));

        var geometry = Geometry.Parse(icon.PathData);
        Assert.True(
            geometry.Bounds.Width > 0 && geometry.Bounds.Height > 0,
            "The globe glyph must have a non-empty geometry.");
    }

    [AvaloniaFact]
    public void An_unknown_icon_key_is_visible_or_throws_instead_of_rendering_blank()
    {
        var icon = new AppIcon();
        var path = new AppPath();

#if DEBUG
        Assert.Throws<InvalidOperationException>(() => icon.IconKey = "definitely-not-a-catalog-key");
        Assert.Throws<InvalidOperationException>(() => path.IconKey = "definitely-not-a-catalog-key");
#else
        icon.IconKey = "definitely-not-a-catalog-key";
        path.IconKey = "definitely-not-a-catalog-key";
        Assert.NotNull(icon.Data);
        Assert.NotNull(path.Data);
        Assert.True(icon.Data!.Bounds.Width > 0 && icon.Data.Bounds.Height > 0);
        Assert.True(path.Data!.Bounds.Width > 0 && path.Data.Bounds.Height > 0);
#endif
    }

    [AvaloniaFact]
    public void An_empty_icon_key_stays_empty_without_throwing()
    {
        var icon = new AppIcon();
        var path = new AppPath();

        icon.IconKey = string.Empty;
        path.IconKey = string.Empty;

        Assert.Null(icon.Data);
        Assert.Null(path.Data);
    }

    [AvaloniaFact]
    public void Every_catalog_icon_has_a_unique_key_and_a_parseable_path()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var icon in UiIcons.All)
        {
            Assert.True(keys.Add(icon.Key), $"Duplicate icon key '{icon.Key}'.");
            Assert.True(UiIcons.IsKnown(icon.Key), $"Icon '{icon.Key}' is not resolvable.");

            var geometry = Geometry.Parse(icon.PathData);
            Assert.True(
                geometry.Bounds.Width > 0 && geometry.Bounds.Height > 0,
                $"Icon '{icon.Key}' has an empty geometry.");
        }
    }

    [Fact]
    public void Every_icon_key_used_in_xaml_exists_in_the_catalog()
    {
        var pattern = new Regex(@"IconKey=""([^""{][^""]*)""", RegexOptions.Compiled);
        var missing = new List<string>();

        foreach (var file in SourceFiles("*.axaml"))
        {
            foreach (Match match in pattern.Matches(File.ReadAllText(file)))
            {
                var key = match.Groups[1].Value;
                if (!AppIcons.IsKnown(key))
                {
                    missing.Add($"{Path.GetFileName(file)} -> {key}");
                }
            }
        }

        Assert.True(
            missing.Count == 0,
            "Icon keys missing from the catalog:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Views_render_icons_through_the_catalog_controls()
    {
        var rawTag = new Regex(@"<PathIcon\b|<Path\b|<Image\b", RegexOptions.Compiled);
        var inlinePath = new Regex(@"Data=""M", RegexOptions.Compiled);
        var offenders = new List<string>();

        foreach (var file in SourceFiles("*.axaml"))
        {
            var text = File.ReadAllText(file);
            if (rawTag.IsMatch(text))
            {
                offenders.Add($"{Path.GetFileName(file)} still uses a raw Path/PathIcon tag.");
            }

            if (inlinePath.IsMatch(text))
            {
                offenders.Add($"{Path.GetFileName(file)} still contains inline icon path data.");
            }
        }

        Assert.True(
            offenders.Count == 0,
            string.Join(Environment.NewLine, offenders));
    }

    private static IEnumerable<string> SourceFiles(string pattern)
    {
        var source = Path.Combine(RepositoryRoot(), "src", "TubeNest");
        return Directory.EnumerateFiles(source, pattern, SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TubeNest.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
