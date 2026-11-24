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
