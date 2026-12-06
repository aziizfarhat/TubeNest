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

    public StoreLoadStatus LastLoadStatus { get; private set; } = StoreLoadStatus.Unknown;

    public IReadOnlyList<Channel>? Load()
    {
        var document = _file.Load();
        if (document is null)
        {
            // Missing, Recovered or Failed: preserve the file-store diagnosis instead of
            // collapsing every null into "missing".
            LastLoadStatus = _file.LastLoadStatus;
            return null;
        }

        if (document.SchemaVersion > CurrentSchemaVersion)
        {
            // Never silently drop fields written by a newer build, and never let the sample
            // library replace a file we cannot understand: keep a copy and start empty.
            _file.Backup("newer-schema");
            LastLoadStatus = StoreLoadStatus.Recovered;
            return Array.Empty<Channel>();
        }

        LastLoadStatus = StoreLoadStatus.Loaded;

        // Version 1 stored the same fields but did not guarantee a unique global rank. Loading
        // normalizes duplicate or negative ranks without writing at startup; the next save stores
        // version 2. Version 0 (a missing value) is treated the same way.
        return document.ToChannels();
    }

    public Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channels);

        if (LastLoadStatus == StoreLoadStatus.Failed)
        {
            throw new StoreUnavailableException(Path);
        }

        return _file.SaveAsync(ChannelDocument.From(channels), cancellationToken);
    }
}
