using TubeNest.Models;
using TubeNest.Services.Channels;

namespace TubeNest.Services.Categories;

/// <summary>
/// Validates and normalizes category drafts. Validation is pure, so the editor can show an
/// error without mutating the catalog, and the manager can rely on the same rules.
/// </summary>
public static class CategoryValidator
{
    public const int MaxNameLength = 60;

    /// <summary>
    /// Trims names and translations, drops empty translations and translations outside
    /// <paramref name="supportedLanguages"/>, and normalizes a valid color. Invalid icons and
    /// colors are kept so <see cref="Validate"/> can report them instead of silently dropping
    /// the user's input.
    /// </summary>
    public static CategoryDraft Normalize(CategoryDraft draft, IEnumerable<string>? supportedLanguages = null)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var allowed = supportedLanguages is null
            ? null
            : new HashSet<string>(supportedLanguages, StringComparer.OrdinalIgnoreCase);

        var translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, value) in draft.Translations ?? new Dictionary<string, string>())
        {
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var trimmedCode = code.Trim();
            if (allowed is not null && !allowed.Contains(trimmedCode))
            {
                continue;
            }

            translations[trimmedCode] = value.Trim();
        }

        var icon = string.IsNullOrWhiteSpace(draft.Icon) ? null : draft.Icon.Trim();
        var color = string.IsNullOrWhiteSpace(draft.Color) ? null : draft.Color.Trim();

        return new CategoryDraft
        {
            BaseName = (draft.BaseName ?? string.Empty).Trim(),
            Translations = translations,
            Icon = icon,
            Color = CategoryColors.Normalize(color) ?? color,
        };
    }

    /// <summary>
    /// Checks a normalized draft against the catalog. Names are compared case- and
    /// accent-insensitively against every base name and translation of every other category, so
    /// two categories can never appear under the same name in one language. A name that already
    /// belonged to the category being edited is grandfathered, so a legacy custom category that
    /// shares a name with a newer built-in can still be edited without silently being renamed.
    /// </summary>
    /// <param name="excludeCategoryId">The category being edited, if any.</param>
    public static CategoryValidationResult Validate(
        CategoryDraft draft,
        CategoryCatalog catalog,
        string? excludeCategoryId = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(catalog);

        if (string.IsNullOrWhiteSpace(draft.BaseName))
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NameRequired);
        }

        if (draft.BaseName.Length > MaxNameLength)
        {
            return CategoryValidationResult.Fail(CategoryValidationError.NameTooLong);
        }

        foreach (var value in draft.Translations.Values)
        {
            if (value.Length > MaxNameLength)
            {
                return CategoryValidationResult.Fail(CategoryValidationError.TranslationTooLong);
            }
        }

        if (!string.IsNullOrWhiteSpace(draft.Color) &&
            !CategoryColors.TryNormalize(draft.Color, out _))
        {
            return CategoryValidationResult.Fail(CategoryValidationError.ColorInvalid);
        }

        if (!string.IsNullOrWhiteSpace(draft.Icon) && !CategoryIcons.IsKnown(draft.Icon))
        {
            return CategoryValidationResult.Fail(CategoryValidationError.IconUnknown);
        }

        var names = new List<string> { draft.BaseName };
        names.AddRange(draft.Translations.Values);

        var grandfathered = new HashSet<string>(StringComparer.Ordinal);
        if (excludeCategoryId is not null &&
            catalog.FindById(excludeCategoryId) is { } edited)
        {
            foreach (var name in AllNames(edited))
            {
                var normalized = ChannelSearch.Normalize(name);
                if (normalized.Length > 0)
                {
                    grandfathered.Add(normalized);
                }
            }
        }

        foreach (var category in catalog.Categories)
        {
            if (excludeCategoryId is not null &&
                string.Equals(category.Id, excludeCategoryId, StringComparison.Ordinal))
            {
                continue;
            }

            if (NamesOverlap(names, category, grandfathered))
            {
                return CategoryValidationResult.Fail(CategoryValidationError.NameDuplicate);
            }
        }

        return CategoryValidationResult.Success;
    }

    private static IEnumerable<string> AllNames(Category category) =>
        new[] { category.BaseName }.Concat(category.Translations.Values);

    private static bool NamesOverlap(
        IEnumerable<string> names,
        Category category,
        HashSet<string> grandfathered)
    {
        var existing = AllNames(category)
            .Select(ChannelSearch.Normalize)
            .Where(name => name.Length > 0)
            .ToArray();

        foreach (var name in names)
        {
            var normalized = ChannelSearch.Normalize(name);
            if (normalized.Length == 0 || grandfathered.Contains(normalized))
            {
                continue;
            }

            if (existing.Contains(normalized, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
