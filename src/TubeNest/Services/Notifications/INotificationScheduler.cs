namespace TubeNest.Services.Notifications;

/// <summary>
/// Waits for a status notification to expire. Injected so the shell's auto-dismiss behaviour can be
/// tested without real time passing.
/// </summary>
public interface INotificationScheduler
{
    /// <summary>Completes after <paramref name="delay"/>, or is cancelled with <paramref name="cancellationToken"/>.</summary>
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}

/// <summary>Production scheduler backed by <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</summary>
public sealed class SystemNotificationScheduler : INotificationScheduler
{
    public static SystemNotificationScheduler Instance { get; } = new();

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, cancellationToken);
}
