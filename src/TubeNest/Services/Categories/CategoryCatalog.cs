using TubeNest.Infrastructure;
using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// The categories available to the application, ordered for display. Built-in categories are
/// merged with the stored custom categories and the stored order; the catalog is the single
/// in-memory source of truth while the application runs.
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

    /// <summary>Raised after the catalog content or order changed.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Replaces the whole catalog, for example after an import. The incoming order is preserved;
    /// sort orders are rewritten as the dense sequence 0..n-1.
    /// </summary>
    public void Replace(IEnumerable<Category> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);

        var ordered = categories
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Id, StringComparer.Ordinal)
            .ToList();

        _categories.Clear();
        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].SortOrder = index;
            _categories.Add(ordered[index]);
        }

        RaiseChanged();
    }

    /// <summary>Categories in display order.</summary>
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

    /// <summary>True when <paramref name="categoryId"/> names a category of this catalog.</summary>
    public bool Contains(string? categoryId) => FindById(categoryId) is not null;

    /// <summary>Appends a category. Returns <c>false</c> when its ID already exists.</summary>
    public bool Add(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        if (string.IsNullOrWhiteSpace(category.Id) || Contains(category.Id))
        {
            return false;
        }

        category.SortOrder = _categories.Count;
        _categories.Add(category);
        RaiseChanged();
        return true;
    }

    /// <summary>Removes a category by ID. Returns <c>false</c> when it does not exist.</summary>
    public bool Remove(string categoryId)
    {
        var category = FindById(categoryId);
        if (category is null)
        {
            return false;
        }

        _categories.Remove(category);
        ReassignSortOrders();
        RaiseChanged();
        return true;
    }

    /// <summary>
    /// Moves a category to <paramref name="newIndex"/> in display order. The index is clamped,
    /// so dropping at either end is well defined. Returns <c>false</c> for an unknown ID.
    /// </summary>
    public bool Move(string categoryId, int newIndex)
    {
        var category = FindById(categoryId);
        if (category is null)
        {
            return false;
        }

        var oldIndex = _categories.IndexOf(category);
        var targetIndex = Math.Clamp(newIndex, 0, _categories.Count - 1);
        if (oldIndex == targetIndex)
        {
            return false;
        }

        _categories.RemoveAt(oldIndex);
        _categories.Insert(targetIndex, category);
        ReassignSortOrders();
        RaiseChanged();
        return true;
    }

    /// <summary>Raises <see cref="Changed"/> after a property of a category was edited.</summary>
    public void NotifyChanged() => RaiseChanged();

    private void ReassignSortOrders()
    {
        for (var index = 0; index < _categories.Count; index++)
        {
            _categories[index].SortOrder = index;
        }
    }

    private void RaiseChanged()
    {
        UiThreadDiagnostics.AssertOnUiThread("CategoryCatalog");
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
