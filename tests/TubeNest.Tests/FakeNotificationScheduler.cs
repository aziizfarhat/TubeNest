using TubeNest.Services.Notifications;

namespace TubeNest.Tests;

/// <summary>
/// Notification delay controlled by the test. The shell awaits the returned task, so completing it
/// makes the auto-dismiss deterministic instead of depending on wall-clock time.
/// </summary>
internal sealed class FakeNotificationScheduler : INotificationScheduler
{
    private TaskCompletionSource? _pending;

    public int CallCount { get; private set; }

    public TimeSpan? LastDelay { get; private set; }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        CallCount++;
        LastDelay = delay;

        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        cancellationToken.Register(() => pending.TrySetCanceled(cancellationToken));
        return pending.Task;
    }

    /// <summary>Completes the current delay, allowing the notification to dismiss.</summary>
    public void Complete() => _pending?.TrySetResult();
}
