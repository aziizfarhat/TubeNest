using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Categories;

/// <summary>The catalog built at startup and whether the stored file needed repair.</summary>
public sealed record CategoryCatalogBuildResult(CategoryCatalog Catalog, bool Repaired);

/// <summary>
/// Merges the built-in categories with <c>categories.json</c>. Custom entries that cannot be
/// displayed are dropped, unknown order entries are ignored, and missing categories are appended,
/// so a hand-edited or partially inconsistent file never prevents startup.
/// </summary>
public static class CategoryCatalogFactory
{
    public const string InconsistentReason = "inconsistent";

    public static CategoryCatalogBuildResult Create(
        IReadOnlyList<Category> builtIns,
        CategoryDocument? document)
    {
        ArgumentNullException.ThrowIfNull(builtIns);

        var repaired = false;
        var byId = new Dictionary<string, Category>(StringComparer.Ordinal);

        foreach (var builtIn in builtIns
                     .OrderBy(category => category.SortOrder)
                     .ThenBy(category => category.Id, StringComparer.Ordinal))
        {
            builtIn.IsBuiltIn = true;
            byId[builtIn.Id] = builtIn;
        }

        var customs = new List<Category>();
        foreach (var stored in document?.CustomCategories ?? Enumerable.Empty<Category>())
        {
            if (stored is null)
            {
                repaired = true;
                continue;
            }

            var category = SanitizeCustom(stored, byId.Keys, ref repaired);
            if (category is null)
            {
                continue;
            }

            // A duplicate custom ID cannot be represented twice; keep the first entry and let
            // the repair flag trigger a backup of the inconsistent file.
            if (byId.ContainsKey(category.Id))
            {
                repaired = true;
                continue;
            }

            byId[category.Id] = category;
            customs.Add(category);
        }

        var order = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (document?.CategoryOrder is { } storedOrder)
        {
            foreach (var id in storedOrder)
            {
                if (string.IsNullOrWhiteSpace(id) ||
                    !seen.Add(id) ||
                    !byId.ContainsKey(id))
                {
                    repaired = true;
                    continue;
                }

                order.Add(id);
            }
        }

        // Append anything the stored order did not mention. On a missing file this is simply
        // the built-in order; on a present file it is an inconsistency worth a backup.
        foreach (var category in byId.Values
                     .OrderBy(category => category.IsBuiltIn ? 0 : 1)
                     .ThenBy(category => category.SortOrder)
                     .ThenBy(category => category.Id, StringComparer.Ordinal))
        {
            if (seen.Add(category.Id))
            {
                order.Add(category.Id);
                if (document is not null)
                {
                    repaired = true;
                }
            }
        }

        var ordered = new List<Category>(order.Count);
        for (var index = 0; index < order.Count; index++)
        {
            var category = byId[order[index]];
            category.SortOrder = index;
            ordered.Add(category);
        }

        return new CategoryCatalogBuildResult(new CategoryCatalog(ordered), repaired);
    }

    private static Category? SanitizeCustom(
        Category stored,
        IEnumerable<string> reservedIds,
        ref bool repaired)
    {
        var category = CategoryDocument.Clone(stored);

        var id = category.Id?.Trim();
        if (string.IsNullOrEmpty(id) ||
            reservedIds.Contains(id, StringComparer.Ordinal))
        {
            repaired = true;
            return null;
        }

        category.Id = id;
        category.IsBuiltIn = false;

        var name = category.BaseName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            repaired = true;
            return null;
        }

        category.BaseName = name;

        var translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, value) in category.Translations ?? new Dictionary<string, string>())
        {
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(value))
            {
                repaired = true;
                continue;
            }

            var trimmedCode = code.Trim();
            var trimmedValue = value.Trim();
            if (!string.Equals(code, trimmedCode, StringComparison.Ordinal) ||
                !string.Equals(value, trimmedValue, StringComparison.Ordinal))
            {
                repaired = true;
            }

            translations[trimmedCode] = trimmedValue;
        }

        if (category.Translations is null || translations.Count != category.Translations.Count)
        {
            repaired = true;
        }

        category.Translations = translations;

        if (!string.IsNullOrWhiteSpace(category.Icon) && !CategoryIcons.IsKnown(category.Icon))
        {
            repaired = true;
            category.Icon = null;
        }

        var normalizedColor = CategoryColors.Normalize(category.Color);
        if (!string.IsNullOrWhiteSpace(category.Color) && normalizedColor is null)
        {
            repaired = true;
            category.Color = null;
        }
        else
        {
            category.Color = normalizedColor;
        }

        return category;
    }
}
