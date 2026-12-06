using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Tests;

/// <summary>Settings store that records writes in memory and can be made slow or fail.</summary>
internal sealed class FakeSettingsStore : ISettingsStore
{
    private readonly object _gate = new();
    private readonly List<AppSettings> _saved = new();

    public AppSettings? LoadResult { get; set; } = new AppSettings();

    public Func<AppSettings, Task>? SaveOverride { get; set; }

    public StoreLoadStatus LastLoadStatus { get; set; } = StoreLoadStatus.Unknown;

    public int SaveCount
    {
        get
        {
            lock (_gate)
            {
                return _saved.Count;
            }
        }
    }

    public IReadOnlyList<AppSettings> Saved
    {
        get
        {
            lock (_gate)
            {
                return _saved.ToList();
            }
        }
    }

    public AppSettings Load() => LoadResult ?? new AppSettings();

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        if (SaveOverride is not null)
        {
            await SaveOverride(settings).ConfigureAwait(false);
        }

        lock (_gate)
        {
            _saved.Add(settings);
        }
    }
}

/// <summary>Channel store that records writes in memory and can be made slow or fail.</summary>
internal sealed class FakeChannelStore : IChannelStore
{
    private readonly object _gate = new();
    private readonly List<IReadOnlyList<Channel>> _saved = new();

    public IReadOnlyList<Channel>? LoadResult { get; set; }

    public Func<IReadOnlyList<Channel>, Task>? SaveOverride { get; set; }

    public StoreLoadStatus LastLoadStatus { get; set; } = StoreLoadStatus.Unknown;

    public int SaveCount
    {
        get
        {
            lock (_gate)
            {
                return _saved.Count;
            }
        }
    }

    public IReadOnlyList<IReadOnlyList<Channel>> Saved
    {
        get
        {
            lock (_gate)
            {
                return _saved.ToList();
            }
        }
    }

    public IReadOnlyList<Channel>? Load() => LoadResult;

    public async Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default)
    {
        if (SaveOverride is not null)
        {
            await SaveOverride(channels).ConfigureAwait(false);
        }

        lock (_gate)
        {
            _saved.Add(channels.ToList());
        }
    }
}

/// <summary>Category store that records writes and backups in memory.</summary>
internal sealed class FakeCategoryStore : ICategoryStore
{
    private readonly object _gate = new();
    private readonly List<CategoryDocument> _saved = new();
    private readonly List<string> _backups = new();

    public CategoryDocument? LoadResult { get; set; }

    public Func<CategoryDocument, Task>? SaveOverride { get; set; }

    public StoreLoadStatus LastLoadStatus { get; set; } = StoreLoadStatus.Unknown;

    public int SaveCount
    {
        get
        {
            lock (_gate)
            {
                return _saved.Count;
            }
        }
    }

    public IReadOnlyList<CategoryDocument> Saved
    {
        get
        {
            lock (_gate)
            {
                return _saved.ToList();
            }
        }
    }

    public IReadOnlyList<string> BackupReasons
    {
        get
        {
            lock (_gate)
            {
                return _backups.ToList();
            }
        }
    }

    public CategoryDocument? Load() => LoadResult;

    public async Task SaveAsync(CategoryDocument document, CancellationToken cancellationToken = default)
    {
        if (SaveOverride is not null)
        {
            await SaveOverride(document).ConfigureAwait(false);
        }

        lock (_gate)
        {
            _saved.Add(document);
        }
    }

    public string? Backup(string reason)
    {
        lock (_gate)
        {
            _backups.Add(reason);
        }

        return null;
    }
}
