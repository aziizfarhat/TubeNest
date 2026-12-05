using Avalonia;
using Avalonia.Media;
using TubeNest.Services.Localization;

namespace TubeNest.Helpers;

/// <summary>
/// Applies the active language's CJK font fallback chain to the shared
/// <c>ContentFontFamily</c> resource and updates it live when the language changes.
/// </summary>
/// <remarks>
/// The first family is always the existing UI font, so Latin text keeps its current metrics.
/// The language-specific families follow, ordered from the preferred native UI font to the
/// cross-platform Noto and Apple alternatives. No font is bundled: Windows and macOS provide
/// their system families, and Linux distributions need the Noto CJK packages documented in the
/// README and <c>docs/PLATFORMS.md</c>. Because every view uses
/// <c>{DynamicResource ContentFontFamily}</c>, replacing the resource updates open windows,
/// dialogs, menus and pickers immediately.
/// </remarks>
public static class AppFontFallback
{
    /// <summary>The existing primary UI family, kept first so Latin text does not change.</summary>
    public const string PrimaryFamily = "Segoe UI";

    private static readonly string[] GenericFallback =
    {
        "Segoe UI Arabic", "Noto Sans Arabic", "Tahoma", "Arial", "Noto Sans",
        "Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR",
        "Yu Gothic UI", "Microsoft YaHei UI", "Malgun Gothic",
    };

    private static ILocalizationService? _localization;

    /// <summary>The comma-separated chain currently published to the application resources.</summary>
    public static string CurrentChain { get; private set; } = Join(PrimaryFamily, GenericFallback);

    /// <summary>Starts following <paramref name="localization"/> and applies the current chain.</summary>
    public static void Initialize(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);

        if (ReferenceEquals(_localization, localization))
        {
            ApplyCurrent();
            return;
        }

        if (_localization is not null)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
        }

        _localization = localization;
        localization.LanguageChanged += OnLanguageChanged;
        ApplyCurrent();
    }

    /// <summary>
    /// Builds the font-family chain for a language code. The UI font stays first, the language
    /// chain follows, and the generic script fallbacks close the list.
    /// </summary>
    public static string ChainFor(string? languageCode)
    {
        var languageSpecific = LanguageRegistry.FontFallbackChainFor(languageCode);
        return Join(PrimaryFamily, languageSpecific.Concat(GenericFallback));
    }

    private static void OnLanguageChanged(object? sender, EventArgs e) => ApplyCurrent();

    private static void ApplyCurrent()
    {
        var chain = ChainFor(_localization?.CurrentLanguage);
        CurrentChain = chain;

        if (Application.Current is not { } application)
        {
            return;
        }

        // The root dictionary takes precedence over the merged Tokens.axaml dictionary, so every
        // existing DynamicResource lookup updates in place.
        application.Resources["ContentFontFamily"] = new FontFamily(chain);
    }

    private static string Join(string primary, IEnumerable<string> fallbacks)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { primary };
        var families = new List<string> { primary };

        foreach (var family in fallbacks)
        {
            if (string.IsNullOrWhiteSpace(family) || !seen.Add(family.Trim()))
            {
                continue;
            }

            families.Add(family.Trim());
        }

        return string.Join(", ", families);
    }
}
