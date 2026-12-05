using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TubeNest.Infrastructure;
using TubeNest.Services.Localization;

namespace TubeNest.Tests;

/// <summary>
/// Guards the resource catalogs and the UI source files against the two failure modes that are
/// invisible at runtime: a translation that silently falls back to English, and a hardcoded
/// string or color that never follows the theme or the language.
/// </summary>
public class LocalizationAuditTests
{
    private static readonly Regex PlaceholderPattern = new(@"\{\d+\}", RegexOptions.Compiled);

    private static readonly Regex XamlKeyPattern = new(
        @"\{loc:Tr\s+([A-Za-z0-9_.]+)\s*\}",
        RegexOptions.Compiled);

    private static readonly Regex CodeKeyPattern = new(
        @"""([A-Z][A-Za-z0-9]*(?:\.[A-Za-z0-9]+)+)""",
        RegexOptions.Compiled);

    private static readonly Regex XamlTextPattern = new(
        @"\b(Text|Content|Header|Title|Watermark|PlaceholderText|ToolTip\.Tip)=""([^""]*)""",
        RegexOptions.Compiled);

    private static readonly Regex StringLiteralPattern = new(
        @"""([^""\r\n]*)""",
        RegexOptions.Compiled);

    private static readonly Regex ColorLiteralPattern = new(
        @"#[0-9A-Fa-f]{6,8}\b",
        RegexOptions.Compiled);

    /// <summary>The only text literal allowed outside the catalogs: the help icon in the editor.</summary>
    private static readonly HashSet<(string File, string Attribute, string Value)> AllowedLiterals = new()
    {
        ("ChannelEditorDialog.axaml", "Text", "?"),
    };

    /// <summary>
    /// The only source file allowed to contain color literals: the curated swatch catalog.
    /// Applied token values are derived from these and published through the theme resources.
    /// </summary>
    private static readonly HashSet<string> AllowedColorFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "AccentPresets.cs",
        "CategoryColors.cs",
    };

    /// <summary>
    /// Product and format names that must survive translation verbatim. The test only requires a
    /// term when the English source contains it, so a term that is not relevant to a key is not
    /// forced into the translation.
    /// </summary>
    private static readonly string[] BrandTerms =
    {
        "TubeNest", "YouTube", "Google", "GitHub", "Avalonia", ".NET", "JSON", "ZIP",
        "API", "PNG", "JPEG", "GIF", "BMP", "WebP", "Windows", "Linux", "macOS",
    };

    /// <summary>
    /// Established non-Latin spellings of a brand name. A translation passes the brand check
    /// when it keeps the Latin term or uses the language's own rendering of it.
    /// </summary>
    private static readonly Dictionary<string, string[]> LocalizedBrandNames = new(StringComparer.Ordinal)
    {
        ["ar"] = new[] { "يوتيوب" }, // Arabic spelling of YouTube in the existing catalog.
    };

    private static readonly HashSet<string> UntranslatedEnglishAllowed = new(StringComparer.Ordinal)
    {
        "App.Name",
        "Common.Version",
        "Channel.UrlPlaceholder",
        "Channel.HandlePlaceholder",
        "Channel.FieldDescription",
        "Channel.Avatar",
        "Selection.DropCount",
        "Category.CustomColorHint",
        "Settings.YouTube.Title",
        "About.DotNet",
        "About.Avalonia",
        "Accent.Violet",
        "Library.Preview.Mode",
        "Library.Count.Avatars",

        // Words that are spelled identically in the target language, or a technical term the
        // language keeps in English. They are listed explicitly so a real leftover is still
        // caught.
        "Channel.FieldHandle",          // German keeps the YouTube term "Handle".
        "Theme.System",                 // German "System" is the same word.
        "Category.Color",               // Spanish "Color" is the same word.
        "Settings.YouTube.Status.Error", // Spanish "Error" is the same word.
    };

    [Fact]
    public void Placeholders_match_between_every_language_and_english()
    {
        var catalogs = LoadCatalogs();
        var english = catalogs.Single(catalog => catalog.Info.Code == "en");

        foreach (var catalog in catalogs.Where(item => item.Info.Code != "en"))
        {
            var requiredCategories = LocalizationPlural.RequiredCategoriesFor(catalog.Info.Code);

            foreach (var entry in english.Strings)
            {
                if (!catalog.Strings.TryGetValue(entry.Key, out var found))
                {
                    // Japanese, Chinese and Korean only define the CLDR "other" form, so an
                    // unused variant is allowed to be absent. Any other missing key is a real
                    // parity failure.
                    if (LocalizationPlural.IsCountedVariant(entry.Key, out _, out var category) &&
                        !requiredCategories.Contains(category))
                    {
                        continue;
                    }

                    Assert.Fail($"{catalog.Info.Code} is missing '{entry.Key}'.");
                    continue;
                }

                var translation = found;
                var expected = PlaceholderPattern.Matches(entry.Value)
                    .Select(match => match.Value)
                    .ToArray();
                var actual = PlaceholderPattern.Matches(translation)
                    .Select(match => match.Value)
                    .ToArray();

                Assert.True(
                    expected.SequenceEqual(actual),
                    $"{catalog.Info.Code} '{entry.Key}' uses [{string.Join(", ", actual)}] but English uses [{string.Join(", ", expected)}].");
            }
        }
    }

    [Fact]
    public void Every_key_referenced_in_xaml_exists_in_english()
    {
        var english = EnglishKeys();
        var missing = new List<string>();

        foreach (var file in SourceFiles("*.axaml"))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in XamlKeyPattern.Matches(text))
            {
                var key = match.Groups[1].Value;
                if (!english.Contains(key))
                {
                    missing.Add($"{Relative(file)} -> {key}");
                }
            }
        }

        Assert.True(missing.Count == 0, "Unknown XAML keys:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Every_key_literal_in_code_exists_in_english()
    {
        var english = EnglishKeys();
        var missing = new List<string>();

        foreach (var file in SourceFiles("*.cs"))
        {
            var text = StripDocumentationComments(File.ReadAllText(file));
            foreach (Match match in CodeKeyPattern.Matches(text))
            {
                var key = match.Groups[1].Value;
                if (!IsKnownKey(english, key))
                {
                    missing.Add($"{Relative(file)} -> {key}");
                }
            }
        }

        Assert.True(missing.Count == 0, "Unknown code keys:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void Xaml_contains_no_hardcoded_ui_strings_outside_the_allow_list()
    {
        var offenders = new List<string>();

        foreach (var file in SourceFiles("*.axaml"))
        {
            var name = Path.GetFileName(file);
            foreach (Match match in XamlTextPattern.Matches(File.ReadAllText(file)))
            {
                var attribute = match.Groups[1].Value;
                var value = match.Groups[2].Value;

                if (value.Length == 0 || value.StartsWith('{'))
                {
                    continue;
                }

                if (AllowedLiterals.Contains((name, attribute, value)))
                {
                    continue;
                }

                offenders.Add($"{Relative(file)} -> {attribute}=\"{value}\"");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Hardcoded UI text (use {loc:Tr} instead):" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void View_code_contains_no_hardcoded_ui_strings()
    {
        var offenders = new List<string>();
        var viewsDirectory = Path.Combine(RepositoryRoot(), "src", "TubeNest", "Views");

        foreach (var file in Directory.EnumerateFiles(viewsDirectory, "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(file)
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal));

            foreach (var line in lines)
            {
                foreach (Match match in StringLiteralPattern.Matches(line))
                {
                    var value = match.Groups[1].Value;
                    if (value.Any(char.IsLetter) && value.Any(char.IsWhiteSpace))
                    {
                        offenders.Add($"{Relative(file)} -> \"{value}\"");
                    }
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Hardcoded UI text in view code:" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Every_icon_has_a_localized_label_in_every_language()
    {
        var catalogs = LoadCatalogs();

        foreach (var icon in TubeNest.Services.Categories.CategoryIcons.All)
        {
            foreach (var catalog in catalogs)
            {
                Assert.True(
                    catalog.Strings.ContainsKey("Category.Icon." + icon.Key),
                    $"{catalog.Info.Code} is missing 'Category.Icon.{icon.Key}'.");
            }
        }
    }

    [Fact]
    public void Colors_only_live_in_the_token_dictionary()
    {
        var offenders = new List<string>();

        foreach (var file in SourceFiles("*.axaml"))
        {
            if (string.Equals(Path.GetFileName(file), "Tokens.axaml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (Match match in ColorLiteralPattern.Matches(File.ReadAllText(file)))
            {
                offenders.Add($"{Relative(file)} -> {match.Value}");
            }
        }

        foreach (var file in SourceFiles("*.cs"))
        {
            if (AllowedColorFiles.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            var text = StripDocumentationComments(File.ReadAllText(file));
            foreach (Match match in ColorLiteralPattern.Matches(text))
            {
                offenders.Add($"{Relative(file)} -> {match.Value}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Color literals belong in Tokens.axaml:" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Every_catalog_defines_exactly_the_english_keys()
    {
        var catalogs = LoadCatalogs();
        var english = catalogs.Single(catalog => catalog.Info.Code == "en").Strings.Keys.ToHashSet(StringComparer.Ordinal);

        foreach (var catalog in catalogs.Where(item => item.Info.Code != "en"))
        {
            var requiredCategories = LocalizationPlural.RequiredCategoriesFor(catalog.Info.Code);
            var required = english
                .Where(key => !LocalizationPlural.IsCountedVariant(key, out _, out var category) ||
                              requiredCategories.Contains(category))
                .ToHashSet(StringComparer.Ordinal);

            var missing = required.Except(catalog.Strings.Keys, StringComparer.Ordinal).ToArray();
            var extra = catalog.Strings.Keys.Except(english, StringComparer.Ordinal).ToArray();

            Assert.True(missing.Length == 0, $"{catalog.Info.Code} is missing: {string.Join(", ", missing)}");
            Assert.True(extra.Length == 0, $"{catalog.Info.Code} has unknown keys: {string.Join(", ", extra)}");
        }
    }

    [Fact]
    public void No_catalog_contains_an_empty_translation()
    {
        foreach (var catalog in LoadCatalogs())
        {
            foreach (var (key, value) in catalog.Strings)
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(value),
                    $"{catalog.Info.Code} has an empty value for '{key}'.");
            }
        }
    }

    [Fact]
    public void Every_counted_base_has_every_plural_variant_its_language_can_select()
    {
        foreach (var catalog in LoadCatalogs())
        {
            var requiredCategories = LocalizationPlural.RequiredCategoriesFor(catalog.Info.Code);

            foreach (var keyBase in LocalizationPlural.CountedKeys)
            {
                foreach (var category in requiredCategories)
                {
                    var key = keyBase + "." + LocalizationPlural.Suffix(category);
                    Assert.True(
                        catalog.Strings.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value),
                        $"{catalog.Info.Code} is missing '{key}'.");
                }
            }
        }
    }

    [Fact]
    public void Japanese_Chinese_and_Korean_define_only_the_other_plural_variant()
    {
        var catalogs = LoadCatalogs();

        foreach (var code in new[] { "ja", "zh-CN", "ko" })
        {
            var catalog = catalogs.Single(item => item.Info.Code == code);

            foreach (var keyBase in LocalizationPlural.CountedKeys)
            {
                var variants = catalog.Strings.Keys
                    .Where(key =>
                        LocalizationPlural.IsCountedVariant(key, out var variantBase, out _) &&
                        variantBase == keyBase)
                    .ToArray();

                Assert.Equal(new[] { keyBase + ".Other" }, variants);
            }
        }
    }

    [Fact]
    public void Cjk_plural_rules_select_other_at_every_boundary()
    {
        foreach (var language in new[] { "ja", "zh-CN", "ko" })
        {
            foreach (var count in new[] { int.MinValue, -1, 0, 1, 2, 3, 5, 11, 21, 100, 1_000_000 })
            {
                Assert.Equal(PluralCategory.Other, LocalizationPlural.Select(language, count));
            }
        }
    }

    [Fact]
    public void No_catalog_mixes_scripts_inside_a_single_word()
    {
        var offenders = new List<string>();

        foreach (var catalog in LoadCatalogs())
        {
            foreach (var (key, value) in catalog.Strings)
            {
                foreach (Match match in Regex.Matches(value, @"[\p{L}\p{M}\p{N}]+"))
                {
                    // A technical Latin token attached to a non-Latin word (Arabic "وhttps") is
                    // legitimate typography, not script contamination. Strip the allow-listed
                    // tokens before deciding whether the word really mixes scripts.
                    var word = match.Value;
                    foreach (var token in LatinTechnicalTokens)
                    {
                        word = word.Replace(token, string.Empty, StringComparison.OrdinalIgnoreCase);
                    }

                    var scripts = word
                        .Where(char.IsLetter)
                        .Select(ScriptOf)
                        .Where(script => script is not null)
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();

                    if (scripts.Length > 1)
                    {
                        // Latin technical terms embedded in CJK text (ID, URL, API, v3,
                        // RRGGBB…) are normal CJK typography and are covered by the brand and
                        // untranslated-value audits. The mixed-word rule still catches Latin
                        // inside Cyrillic or Arabic, and CJK next to those scripts.
                        if (scripts.All(script => script is "Latin" or "Cjk"))
                        {
                            continue;
                        }

                        offenders.Add(
                            $"{catalog.Info.Code} -> {key}: \"{match.Value}\" mixes {string.Join("+", scripts)}");
                    }
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Mixed-script words (check for a Latin letter inside Cyrillic/Arabic text):" +
            Environment.NewLine +
            string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Brand_and_format_names_survive_translation()
    {
        var catalogs = LoadCatalogs();
        var english = catalogs.Single(catalog => catalog.Info.Code == "en");
        var offenders = new List<string>();

        foreach (var catalog in catalogs.Where(item => item.Info.Code != "en"))
        {
            foreach (var (key, source) in english.Strings)
            {
                if (!catalog.Strings.TryGetValue(key, out var translation))
                {
                    continue;
                }

                foreach (var term in BrandTerms)
                {
                    if (!source.Contains(term, StringComparison.Ordinal) ||
                        translation.Contains(term, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var localized = LocalizedBrandNames.TryGetValue(catalog.Info.Code, out var forms) &&
                        forms.Any(form => translation.Contains(form, StringComparison.Ordinal));

                    if (!localized)
                    {
                        offenders.Add($"{catalog.Info.Code} -> {key}: missing \"{term}\" in \"{translation}\"");
                    }
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Brand/format names changed or dropped:" +
            Environment.NewLine +
            string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Cyrillic_catalogs_are_not_mostly_latin_copies()
    {
        foreach (var catalog in LoadCatalogs().Where(item => item.Info.Code is "ru" or "uk"))
        {
            var values = catalog.Strings.Values.ToArray();
            var cyrillic = values.Count(value => value.Any(character => character is >= '\u0400' and <= '\u04FF'));

            Assert.True(
                cyrillic >= values.Length * 9 / 10,
                $"{catalog.Info.Code} has only {cyrillic}/{values.Length} values containing Cyrillic text.");
        }
    }

    private static readonly string[] LatinTechnicalTokens =
    {
        "https", "http", "www", "url", "uri", "api", "json", "zip", "youtube", "tubenest",
        "google", "github", "avalonia", ".net", "png", "jpeg", "gif", "bmp", "webp",
    };

    private static string? ScriptOf(char character) =>
        character switch
        {
            >= '\u0041' and <= '\u005A' or >= '\u0061' and <= '\u007A' => "Latin",
            >= '\u00C0' and <= '\u024F' => "Latin",
            >= '\u0400' and <= '\u04FF' => "Cyrillic",
            >= '\u0500' and <= '\u052F' => "Cyrillic",
            >= '\u0600' and <= '\u06FF' => "Arabic",
            >= '\u0750' and <= '\u077F' => "Arabic",
            >= '\u08A0' and <= '\u08FF' => "Arabic",

            // Han, kana and Hangul are reported as one CJK group for the generic
            // mixed-word audit. Japanese legitimately writes kanji and kana together,
            // and Korean can use hanja, so treating them as separate scripts would
            // create false positives. The per-language test below still forbids the
            // scripts that do not belong to each CJK catalog.
            >= '\u3040' and <= '\u30FF' => "Cjk",
            >= '\u3400' and <= '\u4DBF' => "Cjk",
            >= '\u4E00' and <= '\u9FFF' => "Cjk",
            >= '\uAC00' and <= '\uD7AF' => "Cjk",
            >= '\u1100' and <= '\u11FF' => "Cjk",
            _ => null,
        };

    [Fact]
    public void Cjk_catalogs_use_their_own_scripts_and_no_foreign_kana_or_hangul()
    {
        foreach (var catalog in LoadCatalogs().Where(item => item.Info.Code is "ja" or "zh-CN" or "ko"))
        {
            foreach (var (key, value) in catalog.Strings)
            {
                var hasKana = value.Any(IsKana);
                var hasHangul = value.Any(IsHangul);

                if (catalog.Info.Code == "ja")
                {
                    Assert.False(hasHangul, $"ja -> {key}: Korean Hangul in a Japanese value.");
                }
                else if (catalog.Info.Code == "zh-CN")
                {
                    Assert.False(hasKana, $"zh-CN -> {key}: kana in a Simplified Chinese value.");
                    Assert.False(hasHangul, $"zh-CN -> {key}: Hangul in a Simplified Chinese value.");
                }
                else
                {
                    Assert.False(hasKana, $"ko -> {key}: kana in a Korean value.");
                }
            }
        }
    }

    [Fact]
    public void Cjk_catalogs_are_not_mostly_latin_copies()
    {
        foreach (var catalog in LoadCatalogs().Where(item => item.Info.Code is "ja" or "zh-CN" or "ko"))
        {
            var values = catalog.Strings.Values.ToArray();
            var localized = catalog.Info.Code switch
            {
                "ja" => values.Count(value => value.Any(character => IsKana(character) || IsHan(character))),
                "zh-CN" => values.Count(value => value.Any(IsHan)),
                _ => values.Count(value => value.Any(IsHangul)),
            };

            Assert.True(
                localized >= values.Length * 9 / 10,
                $"{catalog.Info.Code} has only {localized}/{values.Length} values containing its own script.");
        }
    }

    private static bool IsKana(char character) =>
        character is >= '\u3040' and <= '\u30FF';

    private static bool IsHan(char character) =>
        character is >= '\u3400' and <= '\u4DBF' or >= '\u4E00' and <= '\u9FFF';

    private static bool IsHangul(char character) =>
        character is >= '\uAC00' and <= '\uD7AF' or >= '\u1100' and <= '\u11FF';

    [Fact]
    public void Only_allow_listed_values_are_left_untranslated()
    {
        var catalogs = LoadCatalogs();
        var english = catalogs.Single(catalog => catalog.Info.Code == "en");
        var offenders = new List<string>();

        foreach (var catalog in catalogs.Where(item => item.Info.Code != "en"))
        {
            foreach (var (key, value) in english.Strings)
            {
                if (!catalog.Strings.TryGetValue(key, out var translation) ||
                    !string.Equals(value, translation, StringComparison.Ordinal))
                {
                    continue;
                }

                if (UntranslatedEnglishAllowed.Contains(key) ||
                    key.StartsWith("Category.Icon.", StringComparison.Ordinal))
                {
                    continue;
                }

                offenders.Add($"{catalog.Info.Code} -> {key} = \"{translation}\"");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Untranslated values (add a translation or extend the allow-list):" +
            Environment.NewLine +
            string.Join(Environment.NewLine, offenders));
    }

    private static IReadOnlyList<LanguageCatalog> LoadCatalogs() =>
        LanguageCatalogProvider.LoadAll(typeof(AppInfo).Assembly);

    private static HashSet<string> EnglishKeys()
    {
        var english = LoadCatalogs().Single(catalog => catalog.Info.Code == "en");
        return english.Strings.Keys.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// A literal is a known key when it exists verbatim, or when it is a counted base whose
    /// <c>.Other</c> variant exists. Counted strings are resolved through <c>GetCounted</c>.
    /// </summary>
    private static bool IsKnownKey(HashSet<string> english, string key) =>
        english.Contains(key) || english.Contains(key + ".Other");

    private static IEnumerable<string> SourceFiles(string pattern)
    {
        var source = Path.Combine(RepositoryRoot(), "src", "TubeNest");
        return Directory.EnumerateFiles(source, pattern, SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
    }

    private static string StripDocumentationComments(string text) =>
        string.Join(
            Environment.NewLine,
            text.Split('\n').Where(line => !line.TrimStart().StartsWith("///", StringComparison.Ordinal)));

    private static string Relative(string file) =>
        Path.GetRelativePath(RepositoryRoot(), file);

    private static string RepositoryRoot([CallerFilePath] string caller = "")
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(caller)!);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "TubeNest.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test source path.");
    }
}