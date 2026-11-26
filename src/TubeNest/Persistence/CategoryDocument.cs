using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>On-disk shape of <c>categories.json</c>.</summary>
/// <remarks>
/// Built-in categories are not stored: their IDs and names belong to the application. What is
/// stored is the display order of <em>all</em> categories (built-in and custom) plus the custom
/// categories themselves. A channel references a category by its stable ID only.
/// </remarks>
public sealed class CategoryDocument
{
    public int SchemaVersion { get; set; } = CategoryStore.CurrentSchemaVersion;

    /// <summary>
    /// Stable IDs in display order. It may interleave built-in and custom IDs, which is what
    /// allows one list to be reordered as a whole.
    /// </summary>
    public List<string> CategoryOrder { get; set; } = new();

    public List<Category> CustomCategories { get; set; } = new();

    public static CategoryDocument From(IReadOnlyList<Category> orderedCategories)
    {
        ArgumentNullException.ThrowIfNull(orderedCategories);

        return new CategoryDocument
        {
            SchemaVersion = CategoryStore.CurrentSchemaVersion,
            CategoryOrder = orderedCategories.Select(category => category.Id).ToList(),
            CustomCategories = orderedCategories
                .Where(category => !category.IsBuiltIn)
                .Select(Clone)
                .ToList(),
        };
    }

    /// <summary>Copies a category so a later edit cannot change what is about to be written.</summary>
    public static Category Clone(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new Category
        {
            Id = category.Id,
            BaseName = category.BaseName,
            Translations = new Dictionary<string, string>(category.Translations, StringComparer.OrdinalIgnoreCase),
            Icon = category.Icon,
            Color = category.Color,
            SortOrder = category.SortOrder,
            IsBuiltIn = category.IsBuiltIn,
        };
    }
}
