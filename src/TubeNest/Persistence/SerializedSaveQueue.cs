using TubeNest.Infrastructure;

namespace TubeNest.Persistence;

/// <summary>
/// Runs file writes one at a time in the order they were requested. A failed write is recorded
/// instead of thrown at the caller, so the UI thread never observes disk I/O exceptions; the
/// caller can see <see cref="LastError"/> and <see cref="HasUnsavedChanges"/> and retry.
/// </summary>
/// <typeparam name="T">Immutable snapshot type. The caller is responsible for deep-copying it.</typeparam>
/// <remarks>
/// In the default ordered mode every snapshot is written, which keeps an audit of intermediate
/// states. Coalescing mode keeps only the newest pending snapshot: saves already running still
/// finish, then the final state is written once. Services that must preserve every intermediate
/// write (and the existing tests that assert it) use the default mode.
/// </remarks>
public sealed class SerializedSaveQueue<T>
    where T : class
{
    private readonly Func<T, CancellationToken, Task> _save;
    private readonly string _logSource;
    private readonly bool _coalesce;
    private readonly object _gate = new();

    private Task _pending = Task.CompletedTask;
    private long _version;
    private long _savedVersion;
    private Exception? _lastError;

    // Coalescing state only.
    private T? _latest;
    private long _latestVersion;
    private TaskCompletionSource? _latestCompletion;
    private bool _drainScheduled;

    public SerializedSaveQueue(
        Func<T, CancellationToken, Task> save,
        string logSource,
        bool coalesce = false)
    {
        _save = save ?? throw new ArgumentNullException(nameof(save));
        ArgumentException.ThrowIfNullOrWhiteSpace(logSource);
        _logSource = logSource;
        _coalesce = coalesce;
    }

    /// <summary>The last failed write, or <c>null</c> when the newest snapshot reached the disk.</summary>
    public Exception? LastError
    {
        get
        {
            lock (_gate)
            {
                return _lastError;
            }
        }
    }

    /// <summary>True when at least one requested snapshot has not been written successfully.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            lock (_gate)
            {
                return _version > _savedVersion;
            }
        }
    }

    /// <summary>Raised when a snapshot is queued, succeeds or fails. May be on a worker thread.</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Queues <paramref name="snapshot"/>. The returned task completes when this snapshot (or,
    /// in coalescing mode, the newest pending snapshot) has been handled. A failed write still
    /// completes the task: failures are reported through <see cref="LastError"/>.
    /// </summary>
    public Task EnqueueAsync(T snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Task pending;
        if (_coalesce)
        {
            pending = EnqueueCoalesced(snapshot);
        }
        else
        {
            long version;
            lock (_gate)
            {
                _version++;
                version = _version;
                _pending = _pending.ContinueWith(
                    _ => SaveCoreAsync(snapshot, version),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default).Unwrap();

                pending = _pending;
            }
        }

        RaiseStateChanged();
        return pending.WaitAsync(cancellationToken);
    }

    /// <summary>Waits until every snapshot queued so far has been handled.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        Task pending;
        lock (_gate)
        {
            pending = _pending;
        }

        await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task EnqueueCoalesced(T snapshot)
    {
        Task pending;
        lock (_gate)
        {
            _version++;
            _latest = snapshot;
            _latestVersion = _version;
            _latestCompletion ??= new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);

            if (!_drainScheduled)
            {
                _drainScheduled = true;
                _pending = _pending.ContinueWith(
                    _ => DrainAsync(),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default).Unwrap();
            }

            pending = _pending;
        }

        return pending;
    }

    private async Task DrainAsync()
    {
        try
        {
            while (true)
            {
                T snapshot;
                long version;
                TaskCompletionSource completion;

                lock (_gate)
                {
                    if (_latest is null)
                    {
                        _drainScheduled = false;
                        return;
                    }

                    snapshot = _latest;
                    version = _latestVersion;
                    completion = _latestCompletion!;
                    _latest = null;
                    _latestCompletion = null;
                }

                await SaveCoreAsync(snapshot, version).ConfigureAwait(false);
                completion.TrySetResult();
            }
        }
        catch
        {
            lock (_gate)
            {
                _drainScheduled = false;
            }

            throw;
        }
    }

    private async Task SaveCoreAsync(T snapshot, long version)
    {
        Exception? error = null;
        try
        {
            await _save(snapshot, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Every write failure is observable through LastError/HasUnsavedChanges; none may
            // escape into a continuation running on the UI thread.
            error = exception;
        }

        lock (_gate)
        {
            if (error is null)
            {
                _savedVersion = Math.Max(_savedVersion, version);
                _lastError = null;
            }
            else
            {
                _lastError = error;
            }
        }

        if (error is not null)
        {
            AppLog.SaveFailed(_logSource, error);
        }

        RaiseStateChanged();
    }

    private void RaiseStateChanged()
    {
        EventHandler? handler;
        lock (_gate)
        {
            handler = StateChanged;
        }

        handler?.Invoke(this, EventArgs.Empty);
    }
}
