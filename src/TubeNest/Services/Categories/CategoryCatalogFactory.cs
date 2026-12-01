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

        // A new application version can ship additional built-ins. Insert the missing ones right
        // after the last built-in already present, so the user's existing entries (including
        // custom categories) keep their relative order and the new entries join the built-in block.
        var missingBuiltIns = builtIns
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Id, StringComparer.Ordinal)
            .Where(category => !seen.Contains(category.Id))
            .ToArray();

        if (missingBuiltIns.Length > 0)
        {
            var insertAt = 0;
            for (var index = 0; index < order.Count; index++)
            {
                if (byId[order[index]].IsBuiltIn)
                {
                    insertAt = index + 1;
                }
            }

            foreach (var builtIn in missingBuiltIns)
            {
                order.Insert(insertAt++, builtIn.Id);
                seen.Add(builtIn.Id);
            }

            if (document is not null)
            {
                repaired = true;
            }
        }

        // Custom entries the stored order did not mention are appended at the end. On a missing
        // file there are none; on a present file this is an inconsistency worth a backup.
        foreach (var category in byId.Values
                     .Where(category => !category.IsBuiltIn)
                     .OrderBy(category => category.SortOrder)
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
