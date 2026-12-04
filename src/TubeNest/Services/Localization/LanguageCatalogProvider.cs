using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TubeNest.Services.Localization;

/// <summary>
/// Discovers and parses embedded language catalogs.
/// Adding a language means dropping a <c>*.json</c> file into
/// <c>src/TubeNest/Resources/Languages</c> and adding one entry to
/// <see cref="LanguageRegistry"/>. The 35 built-in category names are domain data stored in
/// <c>BuiltInCategories</c> rather than catalog keys, so they are the one extra place a new
/// language must be added.
/// </summary>
public static class LanguageCatalogProvider
{
    private const string ResourcePrefix = "TubeNest.Resources.Languages.";
    private const string ResourceSuffix = ".json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Loads every embedded language catalog from <paramref name="assembly"/>.</summary>
    public static IReadOnlyList<LanguageCatalog> LoadAll(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        var catalogs = new List<LanguageCatalog>();
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith(ResourcePrefix, StringComparison.Ordinal) ||
                !resourceName.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            catalogs.Add(Load(assembly, resourceName));
        }

        if (catalogs.Count == 0)
        {
            throw new InvalidOperationException(
                $"No embedded language catalogs were found in '{assembly.GetName().Name}'.");
        }

        return catalogs;
    }

    /// <summary>Loads a single embedded catalog by its manifest resource name.</summary>
    public static LanguageCatalog Load(Assembly assembly, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return Parse(reader.ReadToEnd(), resourceName);
    }

    /// <summary>
    /// Parses catalog JSON. Exposed so tests can cover malformed files without
    /// touching the real resources.
    /// </summary>
    public static LanguageCatalog Parse(string json, string sourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        LanguageFile? file;
        try
        {
            file = JsonSerializer.Deserialize<LanguageFile>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Language file '{sourceName}' is not valid JSON: {ex.Message}", ex);
        }

        if (file?.Language is null || string.IsNullOrWhiteSpace(file.Language.Code))
        {
            throw new InvalidDataException($"Language file '{sourceName}' is missing the 'language.code' field.");
        }

        if (file.Strings is null || file.Strings.Count == 0)
        {
            throw new InvalidDataException($"Language file '{sourceName}' does not contain any strings.");
        }

        var strings = new Dictionary<string, string>(file.Strings.Count, StringComparer.Ordinal);
        foreach (var (key, value) in file.Strings)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidDataException($"Language file '{sourceName}' contains an empty key.");
            }

            if (value is null)
            {
                throw new InvalidDataException($"Language file '{sourceName}' has a null value for key '{key}'.");
            }

            strings[key] = value;
        }

        var code = file.Language.Code.Trim();
        var definition = LanguageRegistry.Find(code)
            ?? throw new InvalidDataException(
                $"Language file '{sourceName}' uses code '{code}', which has no entry in {nameof(LanguageRegistry)}.");

        // The catalog may provide a more specific display name (for example "French (Canada)"),
        // but direction and plural rules always come from the registry.
        var displayName = string.IsNullOrWhiteSpace(file.Language.DisplayName)
            ? definition.EnglishName
            : file.Language.DisplayName.Trim();
        var nativeName = string.IsNullOrWhiteSpace(file.Language.NativeName)
            ? definition.NativeName
            : file.Language.NativeName.Trim();

        return new LanguageCatalog(
            new LanguageInfo(
                code,
                displayName,
                nativeName,
                definition.Direction,
                definition.PluralRuleId,
                definition.FontFallbackHint),
            strings);
    }

    private sealed class LanguageFile
    {
        public LanguageMetadata? Language { get; set; }

        public Dictionary<string, string>? Strings { get; set; }
    }

    private sealed class LanguageMetadata
    {
        public string? Code { get; set; }

        public string? DisplayName { get; set; }

        public string? NativeName { get; set; }
    }
}
