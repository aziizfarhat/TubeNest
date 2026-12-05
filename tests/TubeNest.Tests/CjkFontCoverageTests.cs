using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using SkiaSharp;
using TubeNest.Helpers;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

/// <summary>
/// Glyph coverage for the three pass L3 catalogs. The test resolves the same font chain the
/// application publishes at runtime and asks the real Skia font manager whether a glyph exists
/// for every character in the catalog. Windows is the supported desktop where the native CJK
/// fonts are guaranteed to exist; other platforms skip with an explicit condition because their
/// system font set is outside this repository's control.
/// </summary>
public class CjkFontCoverageTests
{
    private static readonly string[] CjkLanguages = { "ja", "zh-CN", "ko" };

    [Fact]
    public void Every_character_in_each_cjk_catalog_has_a_glyph_in_its_fallback_chain()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // Linux requires fonts-noto-cjk and macOS supplies PingFang/Apple SD Gothic Neo;
            // those environments are verified manually, not by this Windows-focused test.
            return;
        }

        var catalogs = LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly);
        var uncovered = new List<string>();
        var noFamily = new List<string>();
        var resolvedTypefaces = new List<SKTypeface>();

        try
        {
            foreach (var code in CjkLanguages)
            {
                var catalog = catalogs.Single(item => item.Info.Code == code);
                var families = AppFontFallback.ChainFor(code)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var glyphTypefaces = Resolve(families, resolvedTypefaces);

                if (glyphTypefaces.Count == 0)
                {
                    noFamily.Add(code + ": " + string.Join(", ", families));
                    continue;
                }

                var characters = catalog.Strings.Values
                    .SelectMany(value => value.EnumerateRunes())
                    .Select(rune => rune.Value)
                    .Distinct()
                    .OrderBy(value => value);

                foreach (var codepoint in characters)
                {
                    var rune = new Rune(codepoint);
                    if (Rune.IsWhiteSpace(rune) ||
                        Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control)
                    {
                        continue;
                    }

                    if (!glyphTypefaces.Any(typeface => typeface.GetGlyph(codepoint) != 0))
                    {
                        uncovered.Add($"{code}: {Describe(codepoint)} in \"{FindValue(catalog, codepoint)}\"");
                    }
                }
            }
        }
        finally
        {
            foreach (var typeface in resolvedTypefaces)
            {
                typeface.Dispose();
            }
        }

        Assert.True(
            noFamily.Count == 0,
            "No declared fallback family could be loaded:" + Environment.NewLine +
            string.Join(Environment.NewLine, noFamily));

        Assert.True(
            uncovered.Count == 0,
            "Characters without a glyph in the language fallback chain:" + Environment.NewLine +
            string.Join(Environment.NewLine, uncovered.Take(40)));
    }

    [AvaloniaFact]
    public void The_font_chain_keeps_the_ui_font_first_and_changes_live()
    {
        Assert.StartsWith("Segoe UI, Yu Gothic UI", AppFontFallback.ChainFor("ja"), StringComparison.Ordinal);
        Assert.StartsWith("Segoe UI, Microsoft YaHei UI", AppFontFallback.ChainFor("zh-CN"), StringComparison.Ordinal);
        Assert.StartsWith("Segoe UI, Malgun Gothic", AppFontFallback.ChainFor("ko"), StringComparison.Ordinal);
        Assert.StartsWith("Segoe UI, Segoe UI Arabic", AppFontFallback.ChainFor("ar"), StringComparison.Ordinal);

        var localization = new LocalizationService(
            LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly));

        try
        {
            AppFontFallback.Initialize(localization);
            localization.SetLanguage("ja");
            Dispatcher.UIThread.RunJobs();

            var japanese = ResourceValue();
            Assert.Contains("Yu Gothic UI", japanese, StringComparison.Ordinal);

            localization.SetLanguage("ko");
            Dispatcher.UIThread.RunJobs();

            var korean = ResourceValue();
            Assert.Contains("Malgun Gothic", korean, StringComparison.Ordinal);
            Assert.NotEqual(japanese, korean);
        }
        finally
        {
            localization.SetLanguage("en");
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static string ResourceValue()
    {
        var application = Application.Current;
        Assert.NotNull(application);
        Assert.True(
            application!.TryGetResource("ContentFontFamily", null, out var value),
            "ContentFontFamily resource was not found.");
        return value switch
        {
            FontFamily family => family.ToString(),
            string text => text,
            _ => value?.ToString() ?? string.Empty,
        };
    }

    /// <summary>
    /// Resolves each requested family through Skia and keeps only families that really exist.
    /// Skia returns its default typeface when a name is unknown, so the returned family name is
    /// compared with the requested one before the glyph map is trusted.
    /// </summary>
    private static List<SKTypeface> Resolve(IEnumerable<string> families, List<SKTypeface> owned)
    {
        var resolved = new List<SKTypeface>();
        foreach (var family in families)
        {
            var typeface = SKTypeface.FromFamilyName(family);
            if (typeface is null)
            {
                continue;
            }

            if (!string.Equals(typeface.FamilyName, family, StringComparison.OrdinalIgnoreCase))
            {
                typeface.Dispose();
                continue;
            }

            resolved.Add(typeface);
            owned.Add(typeface);
        }

        return resolved;
    }

    private static string FindValue(LanguageCatalog catalog, int codepoint) =>
        catalog.Strings.Values.FirstOrDefault(value => value.EnumerateRunes().Any(rune => rune.Value == codepoint))
        ?? string.Empty;

    private static string Describe(int codepoint) => "U+" + codepoint.ToString("X4") + " '" + char.ConvertFromUtf32(codepoint) + "'";
}
