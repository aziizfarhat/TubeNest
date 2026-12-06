using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Reads and writes <c>secrets.json</c> with schema handling and recovery.</summary>
public sealed class SecretsStore : ISecretsStore
{
    public const int CurrentSchemaVersion = 1;

    private readonly JsonFileStore<SecretsDocument> _file;

    public SecretsStore(string path)
    {
        _file = new JsonFileStore<SecretsDocument>(path);
    }

    /// <summary>Path of the underlying JSON file, exposed for diagnostics and tests.</summary>
    public string Path => _file.Path;

    public StoreLoadStatus LastLoadStatus { get; private set; } = StoreLoadStatus.Unknown;

    public AppSecrets Load()
    {
        var document = _file.Load();
        if (document is null)
        {
            LastLoadStatus = _file.LastLoadStatus;
            return new AppSecrets();
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            _file.Backup("newer-schema");
            LastLoadStatus = StoreLoadStatus.Recovered;
            return new AppSecrets();
        }

        LastLoadStatus = StoreLoadStatus.Loaded;
        return document.ToSecrets();
    }

    public Task SaveAsync(AppSecrets secrets, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        if (LastLoadStatus == StoreLoadStatus.Failed)
        {
            throw new StoreUnavailableException(Path);
        }

        return _file.SaveAsync(SecretsDocument.From(secrets), cancellationToken);
    }
}
