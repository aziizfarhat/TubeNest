using System.Text;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

/// <summary>
/// Test-only right-to-left pseudo-language. It reuses the English catalog, grows every value by
/// about 40% with Arabic filler, and declares RTL direction so a single layout test exercises
/// both text expansion and mirroring. It lives in the test assembly, so no Release build of the
/// application ever ships it.
/// </summary>
public static class PseudoLocalization
{
    public const string Code = "qps";

    public static LanguageCatalog CreateCatalog()
    {
        var english = LanguageCatalogProvider
            .LoadAll(typeof(AppInfo).Assembly)
            .Single(catalog => catalog.Info.Code == LocalizationService.FallbackLanguageCode);

        var strings = new Dictionary<string, string>(english.Strings.Count, StringComparer.Ordinal);
        foreach (var (key, value) in english.Strings)
        {
            strings[key] = Expand(value);
        }

        return new LanguageCatalog(
            new LanguageInfo(
                Code,
                "Pseudo (RTL)",
                "Pseudo (RTL)",
                LanguageDirection.RightToLeft,
                "en",
                "Noto Sans Arabic"),
            strings);
    }

    public static LocalizationService CreateService()
    {
        var catalogs = LanguageCatalogProvider
            .LoadAll(typeof(AppInfo).Assembly)
            .Where(catalog => !string.Equals(catalog.Info.Code, Code, StringComparison.OrdinalIgnoreCase))
            .Append(CreateCatalog())
            .ToArray();

        var service = new LocalizationService(catalogs);
        service.SetLanguage(Code);
        return service;
    }

    /// <summary>Grows a value by roughly 40% without touching its placeholders.</summary>
    public static string Expand(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var target = (int)Math.Ceiling(value.Length * 1.4);
        var builder = new StringBuilder(value);
        while (builder.Length < target)
        {
            builder.Append(" نص");
        }

        return builder.ToString();
    }
}
