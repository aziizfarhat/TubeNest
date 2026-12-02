using TubeNest.Infrastructure;
using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>
/// In-memory settings with an ordered background save queue. One instance per process.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    private readonly ISettingsStore _store;
    private readonly object _gate = new();

    private AppSettings _current;
    private Task _pending = Task.CompletedTask;
    private Exception? _lastError;

    public SettingsService(ISettingsStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _current = store.Load() ?? new AppSettings();
    }

    /// <summary>Constructor overload for tests that need to start from specific settings.</summary>
    public SettingsService(ISettingsStore store, AppSettings initial)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _current = initial ?? throw new ArgumentNullException(nameof(initial));
    }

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

            // Chain each save after the previous one. A failed write records its error and
            // lets the next write proceed, so a transient failure cannot stall the queue.
            var snapshot = updated;
            _pending = _pending.ContinueWith(
                _ => SaveCoreAsync(snapshot),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default).Unwrap();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        Task pending;
        lock (_gate)
        {
            pending = _pending;
        }

        await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveCoreAsync(AppSettings settings)
    {
        Exception? error = null;
        try
        {
            await _store.SaveAsync(settings).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = exception;
        }

        lock (_gate)
        {
            _lastError = error;
        }

        if (error is not null)
        {
            AppLog.SaveFailed("settings-save", error);
        }
    }
}
