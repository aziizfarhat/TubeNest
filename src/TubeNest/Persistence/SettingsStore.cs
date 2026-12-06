using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Reads and writes <c>settings.json</c> with schema handling and recovery.</summary>
public sealed class SettingsStore : ISettingsStore
{
    public const int CurrentSchemaVersion = 1;

    private readonly JsonFileStore<SettingsDocument> _file;

    public SettingsStore(string path)
    {
        _file = new JsonFileStore<SettingsDocument>(path);
    }

    /// <summary>Path of the underlying JSON file, exposed for diagnostics and tests.</summary>
    public string Path => _file.Path;

    public StoreLoadStatus LastLoadStatus { get; private set; } = StoreLoadStatus.Unknown;

    public AppSettings Load()
    {
        var document = _file.Load();
        if (document is null)
        {
            LastLoadStatus = _file.LastLoadStatus;
            return new AppSettings();
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            // A newer build wrote this file. Keep a copy and fall back to defaults rather
            // than silently discarding fields the current version does not understand.
            _file.Backup("newer-schema");
            LastLoadStatus = StoreLoadStatus.Recovered;
            return new AppSettings();
        }

        // Version 0 (or a missing value) is treated as version 1: there are no migrations yet.
        LastLoadStatus = StoreLoadStatus.Loaded;
        return document.ToSettings();
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (LastLoadStatus == StoreLoadStatus.Failed)
        {
            throw new StoreUnavailableException(Path);
        }

        return _file.SaveAsync(SettingsDocument.From(settings), cancellationToken);
    }
}
