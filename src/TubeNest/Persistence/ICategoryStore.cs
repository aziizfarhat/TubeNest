namespace TubeNest.Persistence;

/// <summary>Loads and saves the category order and custom categories.</summary>
public interface ICategoryStore
{
    /// <summary>
    /// Returns the stored document, or <c>null</c> when no file exists or it could not be read.
    /// A null document means "use the built-in defaults", never "there are no categories".
    /// </summary>
    CategoryDocument? Load();

    Task SaveAsync(CategoryDocument document, CancellationToken cancellationToken = default);

    /// <summary>Copies the current file aside before it is repaired or replaced.</summary>
    string? Backup(string reason);

    /// <summary>How the most recent <see cref="Load"/> ended.</summary>
    StoreLoadStatus LastLoadStatus => StoreLoadStatus.Unknown;
}
