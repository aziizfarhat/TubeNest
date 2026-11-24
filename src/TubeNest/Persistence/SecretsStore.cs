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

    public AppSecrets Load()
    {
        var document = _file.Load();
        if (document is null)
        {
            return new AppSecrets();
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            _file.Backup("newer-schema");
            return new AppSecrets();
        }

        return document.ToSecrets();
    }

    public Task SaveAsync(AppSecrets secrets, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        return _file.SaveAsync(SecretsDocument.From(secrets), cancellationToken);
    }
}
