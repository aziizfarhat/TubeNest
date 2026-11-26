namespace TubeNest.Models;

/// <summary>
/// The user-editable values of a category, as collected by the editor before validation.
/// Keeping this separate from <see cref="Category"/> means an invalid draft never reaches the
/// catalog or the file.
/// </summary>
public sealed class CategoryDraft
{
    public string BaseName { get; set; } = string.Empty;

    /// <summary>Optional translations keyed by language code.</summary>
    public Dictionary<string, string> Translations { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Icon { get; set; }

    public string? Color { get; set; }

    /// <summary>Copies the values of an existing category into a draft for editing.</summary>
    public static CategoryDraft FromCategory(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new CategoryDraft
        {
            BaseName = category.BaseName,
            Translations = new Dictionary<string, string>(category.Translations, StringComparer.OrdinalIgnoreCase),
            Icon = category.Icon,
            Color = category.Color,
        };
    }
}
