namespace TubeNest.ViewModels;

/// <summary>Event arguments carrying the category a sidebar action applies to.</summary>
public sealed class CategoryRequestedEventArgs : EventArgs
{
    public CategoryRequestedEventArgs(string categoryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        CategoryId = categoryId;
    }

    public string CategoryId { get; }
}
