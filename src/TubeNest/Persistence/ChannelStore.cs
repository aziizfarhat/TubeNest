using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Reads and writes <c>channels.json</c> with schema handling and recovery.</summary>
public sealed class ChannelStore : IChannelStore
{
    public const int CurrentSchemaVersion = 2;

    private readonly JsonFileStore<ChannelDocument> _file;

    public ChannelStore(string path)
    {
        _file = new JsonFileStore<ChannelDocument>(path);
    }

    /// <summary>Path of the underlying JSON file, exposed for diagnostics and tests.</summary>
    public string Path => _file.Path;

    public ChannelStoreLoadStatus LastLoadStatus { get; private set; } = ChannelStoreLoadStatus.Unknown;

    public IReadOnlyList<Channel>? Load()
    {
        var existed = File.Exists(_file.Path);
        var document = _file.Load();
        if (document is null)
        {
            LastLoadStatus = existed ? ChannelStoreLoadStatus.Failed : ChannelStoreLoadStatus.Missing;
            return null;
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            // Never silently drop fields written by a newer build, and never let the sample
            // library replace a file we cannot understand: keep a copy and start empty.
            _file.Backup("newer-schema");
            LastLoadStatus = ChannelStoreLoadStatus.Recovered;
            return Array.Empty<Channel>();
        }

        LastLoadStatus = ChannelStoreLoadStatus.Loaded;

        // Version 1 stored the same fields but did not guarantee a unique global rank. Loading
        // normalizes duplicate or negative ranks without writing at startup; the next save stores
        // version 2. Version 0 (a missing value) is treated the same way.
        return document.ToChannels();
    }

    public Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channels);
        return _file.SaveAsync(ChannelDocument.From(channels), cancellationToken);
    }
}
