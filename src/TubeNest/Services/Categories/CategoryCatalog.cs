using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// Read-only lookup over the available categories. Phase 2 only knows the built-in set;
/// Phase 4 adds custom categories and persistence behind this type.
/// </summary>
public sealed class CategoryCatalog
{
    private readonly List<Category> _categories;

    public CategoryCatalog(IEnumerable<Category> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);

        _categories = categories
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Categories ordered by <see cref="Category.SortOrder"/>.</summary>
    public IReadOnlyList<Category> Categories => _categories;

    /// <summary>Finds a category by its stable ID. Returns <c>null</c> for the virtual Uncategorized filter.</summary>
    public Category? FindById(string? categoryId)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
        {
            return null;
        }

        return _categories.FirstOrDefault(category =>
            string.Equals(category.Id, categoryId, StringComparison.Ordinal));
    }
}
