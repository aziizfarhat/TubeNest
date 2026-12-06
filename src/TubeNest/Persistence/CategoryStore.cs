namespace TubeNest.Persistence;

/// <summary>Reads and writes <c>categories.json</c> with schema handling and recovery.</summary>
public sealed class CategoryStore : ICategoryStore
{
    public const int CurrentSchemaVersion = 1;

    private readonly JsonFileStore<CategoryDocument> _file;

    public CategoryStore(string path)
    {
        _file = new JsonFileStore<CategoryDocument>(path);
    }

    /// <summary>Path of the underlying JSON file, exposed for diagnostics and tests.</summary>
    public string Path => _file.Path;

    public StoreLoadStatus LastLoadStatus { get; private set; } = StoreLoadStatus.Unknown;

    public CategoryDocument? Load()
    {
        var document = _file.Load();
        if (document is null)
        {
            // Missing, Recovered or Failed: the file-store diagnosis is what lets the composition
            // root block writes after an unreadable file and warn after a repaired one.
            LastLoadStatus = _file.LastLoadStatus;
            return null;
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            // A newer build wrote this file. Keep a copy and fall back to the built-in order
            // rather than interpreting fields this version does not understand.
            _file.Backup("newer-schema");
            LastLoadStatus = StoreLoadStatus.Recovered;
            return null;
        }

        // Version 0 (or a missing value) is treated as version 1: there are no migrations yet.
        LastLoadStatus = StoreLoadStatus.Loaded;
        return document;
    }

    public Task SaveAsync(CategoryDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (LastLoadStatus == StoreLoadStatus.Failed)
        {
            throw new StoreUnavailableException(Path);
        }

        return _file.SaveAsync(document, cancellationToken);
    }

    public string? Backup(string reason) => _file.Backup(reason);
}
