using System.Collections.Specialized;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Services.Channels;

namespace TubeNest.Persistence;

/// <summary>
/// Persists the channel library whenever it changes, without ever saving the initial load.
/// </summary>
/// <remarks>
/// Create and <see cref="Activate"/> this after the startup load. Development sample data is
/// in-memory only: it is written to disk as soon as the user actually changes the library,
/// and even then it goes to the development data folder (see <see cref="AppDataPaths"/>).
/// </remarks>
public sealed class ChannelLibraryPersistence : IDisposable
{
    private readonly ChannelLibrary _library;
    private readonly IChannelStore _store;
    private readonly object _gate = new();

    private Task _pending = Task.CompletedTask;
    private Exception? _lastError;
    private bool _active;

    public ChannelLibraryPersistence(ChannelLibrary library, IChannelStore store)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>The last write failure, or <c>null</c>. Saves never throw on the caller's thread.</summary>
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

    /// <summary>Starts observing the library. Calling this more than once has no effect.</summary>
    public void Activate()
    {
        lock (_gate)
        {
            if (_active)
            {
                return;
            }

            // Subscribe under the same gate so a change cannot slip between the flag and
            // the subscription.
            _library.CollectionChanged += OnLibraryChanged;
            _active = true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (!_active)
            {
                return;
            }

            _active = false;
        }

        _library.CollectionChanged -= OnLibraryChanged;
    }

    /// <summary>Waits until every queued write has completed.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        Task pending;
        lock (_gate)
        {
            pending = _pending;
        }

        await pending.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Queues a save of the current channel set even though no collection change occurred.
    /// Used when a category is deleted and its channels are reassigned in place.
    /// </summary>
    /// <returns>The queued write, which completes when that snapshot reaches the disk.</returns>
    public Task SaveSnapshotAsync(CancellationToken cancellationToken = default)
    {
        Task pending;
        lock (_gate)
        {
            // Snapshot now so later UI changes cannot alter what this queued write stores.
            IReadOnlyList<Channel> snapshot = _library.ToList();
            _pending = _pending.ContinueWith(
                _ => SaveCoreAsync(snapshot),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default).Unwrap();

            pending = _pending;
        }

        return pending.WaitAsync(cancellationToken);
    }

    private void OnLibraryChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        lock (_gate)
        {
            if (!_active)
            {
                return;
            }

            // Snapshot now: later UI changes must not alter what this queued write stores.
            IReadOnlyList<Channel> snapshot = _library.ToList();
            _pending = _pending.ContinueWith(
                _ => SaveCoreAsync(snapshot),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default).Unwrap();
        }
    }

    private async Task SaveCoreAsync(IReadOnlyList<Channel> channels)
    {
        Exception? error = null;
        try
        {
            await _store.SaveAsync(channels).ConfigureAwait(false);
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
            AppLog.SaveFailed("channel-save", error);
        }
    }
}
