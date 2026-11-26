using TubeNest.Models;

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
    /// Checks a normalized draft against the catalog. Names are compared case-insensitively
    /// against every base name and translation of every other category, so two categories can
    /// never appear under the same name in one language.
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

        foreach (var category in catalog.Categories)
        {
            if (excludeCategoryId is not null &&
                string.Equals(category.Id, excludeCategoryId, StringComparison.Ordinal))
            {
                continue;
            }

            if (NamesOverlap(names, category))
            {
                return CategoryValidationResult.Fail(CategoryValidationError.NameDuplicate);
            }
        }

        return CategoryValidationResult.Success;
    }

    private static bool NamesOverlap(IEnumerable<string> names, Category category)
    {
        var existing = new[] { category.BaseName }.Concat(category.Translations.Values);

        foreach (var name in names)
        {
            foreach (var other in existing)
            {
                if (string.Equals(name, other, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
