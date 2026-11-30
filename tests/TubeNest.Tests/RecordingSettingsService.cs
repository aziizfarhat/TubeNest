using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Tests;

/// <summary>
/// In-memory settings service for view-model tests. It records every update without
/// touching the disk.
/// </summary>
internal sealed class RecordingSettingsService : ISettingsService
{
    public RecordingSettingsService(AppSettings? initial = null)
    {
        Current = initial ?? new AppSettings();
    }

    public AppSettings Current { get; private set; }

    public int UpdateCount { get; private set; }

    public event EventHandler? Changed;

    public Exception? LastError => null;

    public void Update(Func<AppSettings, AppSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        Current = update(Current);
        UpdateCount++;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
