using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>
/// In-memory settings with an ordered background save queue. One instance per process.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    private readonly ISettingsStore _store;
    private readonly SerializedSaveQueue<AppSettings> _queue;
    private readonly object _gate = new();

    private AppSettings _current;
    private bool _blockedPending;

    public SettingsService(ISettingsStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _current = store.Load() ?? new AppSettings();
        LoadStatus = store.LastLoadStatus;
        _queue = CreateQueue();
    }

    /// <summary>Constructor overload for tests that need to start from specific settings.</summary>
    public SettingsService(ISettingsStore store, AppSettings initial)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _current = initial ?? throw new ArgumentNullException(nameof(initial));
        LoadStatus = store.LastLoadStatus;
        _queue = CreateQueue();
    }

    /// <summary>How the last startup load of <c>settings.json</c> ended.</summary>
    public StoreLoadStatus LoadStatus { get; }

    /// <summary>True when the file could not be read; in-memory changes are never written.</summary>
    public bool IsWriteBlocked => LoadStatus == StoreLoadStatus.Failed;

    public AppSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event EventHandler? Changed;

    /// <summary>Raised when a snapshot is queued, succeeds or fails. May be on a worker thread.</summary>
    public event EventHandler? SaveStateChanged;

    public Exception? LastError => _queue.LastError;

    /// <summary>True while the newest in-memory value has not reached the disk.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            lock (_gate)
            {
                return _blockedPending || _queue.HasUnsavedChanges;
            }
        }
    }

    public void Update(Func<AppSettings, AppSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        AppSettings updated;
        lock (_gate)
        {
            updated = update(_current);
            if (ReferenceEquals(updated, _current) || updated == _current)
            {
                return;
            }

            _current = updated;

            if (IsWriteBlocked)
            {
                // The file exists but could not be read. Keep the value in memory, never
                // overwrite the unknown original, and let the shell show a persistent notice.
                _blockedPending = true;
            }
            else
            {
                _ = _queue.EnqueueAsync(updated);
            }
        }

        if (IsWriteBlocked)
        {
            SaveStateChanged?.Invoke(this, EventArgs.Empty);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task FlushAsync(CancellationToken cancellationToken = default) =>
        _queue.FlushAsync(cancellationToken);

    /// <summary>Queues the newest settings again after a failed write.</summary>
    public Task RetryAsync(CancellationToken cancellationToken = default)
    {
        if (IsWriteBlocked)
        {
            return Task.CompletedTask;
        }

        AppSettings snapshot;
        lock (_gate)
        {
            snapshot = _current;
        }

        return _queue.EnqueueAsync(snapshot, cancellationToken);
    }

    private SerializedSaveQueue<AppSettings> CreateQueue()
    {
        var queue = new SerializedSaveQueue<AppSettings>(
            (settings, _) => _store.SaveAsync(settings),
            "settings-save");
        queue.StateChanged += (_, _) => SaveStateChanged?.Invoke(this, EventArgs.Empty);
        return queue;
    }
}
