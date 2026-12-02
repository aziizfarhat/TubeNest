namespace TubeNest.Infrastructure;

/// <summary>
/// Marshals work that touches Avalonia objects or view-model collections onto the UI thread.
/// Services that mix disk I/O with in-memory state depend on this instead of assuming a context.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>True when the caller is already on the UI thread.</summary>
    bool IsOnUiThread { get; }

    /// <summary>Runs <paramref name="action"/> on the UI thread and completes when it has finished.</summary>
    Task InvokeAsync(Action action);
}

/// <summary>Runs work inline. Used by unit tests that have no Avalonia message loop.</summary>
public sealed class InlineUiDispatcher : IUiDispatcher
{
    public bool IsOnUiThread => true;

    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
        return Task.CompletedTask;
    }
}
