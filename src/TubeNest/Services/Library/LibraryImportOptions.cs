namespace TubeNest.Services.Library;

/// <summary>How an archive is combined with the current library.</summary>
public enum LibraryImportMode
{
    /// <summary>Keep the current library and append what the archive adds (default).</summary>
    Merge,

    /// <summary>Replace channels and categories with the archive content.</summary>
    Replace,
}

/// <summary>What to do when an imported channel already exists.</summary>
public enum LibraryDuplicateStrategy
{
    /// <summary>Keep the current channel and skip the imported one (default).</summary>
    KeepExisting,

    /// <summary>Overwrite the current channel values with the imported ones.</summary>
    ReplaceWithImported,
}

/// <summary>The user's choices from the import preview.</summary>
public sealed record LibraryImportOptions(
    LibraryImportMode Mode,
    LibraryDuplicateStrategy DuplicateStrategy,
    bool ImportAppearance)
{
    public static LibraryImportOptions Default { get; } =
        new(LibraryImportMode.Merge, LibraryDuplicateStrategy.KeepExisting, ImportAppearance: false);
}
