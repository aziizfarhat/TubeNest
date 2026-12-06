using System.Collections.Specialized;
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
/// A store whose load failed never activates, so its file cannot be overwritten.
/// </remarks>
public sealed class ChannelLibraryPersistence : IDisposable
{
    private readonly ChannelLibrary _library;
    private readonly IChannelStore _store;
    private readonly SerializedSaveQueue<ChannelDocument> _queue;
    private readonly object _gate = new();
    private bool _active;

    public ChannelLibraryPersistence(ChannelLibrary library, IChannelStore store)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _queue = new SerializedSaveQueue<ChannelDocument>(
            (document, _) => _store.SaveAsync(document.Channels),
            "channel-save");
        _queue.StateChanged += (_, _) => SaveStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The last write failure, or <c>null</c>. Saves never throw on the caller's thread.</summary>
    public Exception? LastError => _queue.LastError;

    /// <summary>True when a snapshot has not reached the disk (including after a failed write).</summary>
    public bool HasUnsavedChanges => _queue.HasUnsavedChanges;

    /// <summary>True when the startup load failed and writes must stay disabled.</summary>
    public bool IsWriteBlocked => _store.LastLoadStatus == StoreLoadStatus.Failed;

    /// <summary>Raised when a snapshot is queued, succeeds or fails. May be on a worker thread.</summary>
    public event EventHandler? SaveStateChanged;

    /// <summary>Starts observing the library. Calling this more than once has no effect.</summary>
    /// <remarks>A failed load refuses to activate so the unreadable file is never overwritten.</remarks>
    public void Activate()
    {
        if (IsWriteBlocked)
        {
            return;
        }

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
    public Task FlushAsync(CancellationToken cancellationToken = default) =>
        _queue.FlushAsync(cancellationToken);

    /// <summary>
    /// Queues a save of the current channel set even though no collection change occurred.
    /// Used when a category is deleted and its channels are reassigned in place.
    /// </summary>
    /// <returns>The queued write, which completes when that snapshot reaches the disk.</returns>
    public Task SaveSnapshotAsync(CancellationToken cancellationToken = default)
    {
        if (IsWriteBlocked)
        {
            return Task.CompletedTask;
        }

        var snapshot = ChannelDocument.Capture(_library);
        return _queue.EnqueueAsync(snapshot, cancellationToken);
    }

    /// <summary>Queues the latest full library again after a failed write.</summary>
    public Task RetryAsync(CancellationToken cancellationToken = default) =>
        SaveSnapshotAsync(cancellationToken);

    private void OnLibraryChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        lock (_gate)
        {
            if (!_active)
            {
                return;
            }

            // Capture a deep copy now: later UI changes must not alter what this write stores.
            var snapshot = ChannelDocument.Capture(_library);
            _ = _queue.EnqueueAsync(snapshot);
        }
    }
}
