using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>
/// Holds the current preferences in memory and persists them in the background.
/// </summary>
/// <remarks>
/// Saving is queued so the UI thread never waits for disk I/O. Updates made in quick
/// succession are written in order, so the last value always wins.
/// </remarks>
public interface ISettingsService
{
    /// <summary>Current settings. The returned record is immutable, so it is safe to keep.</summary>
    AppSettings Current { get; }

    /// <summary>Raised after <see cref="Current"/> changed (not when settings are loaded).</summary>
    event EventHandler? Changed;

    /// <summary>
    /// Replaces the current settings with the result of <paramref name="update"/> and queues a
    /// write. The update runs immediately on the calling thread.
    /// </summary>
    void Update(Func<AppSettings, AppSettings> update);

    /// <summary>Waits until every queued write has completed.</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);

    /// <summary>The last write failure, or <c>null</c>. Saves never throw on the caller's thread.</summary>
    Exception? LastError { get; }
}
