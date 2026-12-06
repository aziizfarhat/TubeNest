namespace TubeNest.Infrastructure;

/// <summary>
/// Starts a background operation from a synchronous UI path without letting an unexpected
/// exception escape into an unobserved task. The failure is logged and may be surfaced as a
/// localized notification; secrets and library content are never written to the log here.
/// </summary>
public static class FireAndForget
{
    /// <summary>
    /// Runs <paramref name="operation"/> and observes every failure. Cancellation is normal and
    /// silent; any other exception is logged and passed to <paramref name="onFailure"/>.
    /// </summary>
    public static void Run(Func<Task> operation, string source, Action<Exception>? onFailure = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        _ = ObserveAsync(operation, source, onFailure);
    }

    private static async Task ObserveAsync(Func<Task> operation, string source, Action<Exception>? onFailure)
    {
        try
        {
            await operation().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // A cancelled dialog or navigation is not an error.
        }
        catch (Exception exception)
        {
            AppLog.Error(source, exception);

            if (onFailure is null)
            {
                return;
            }

            try
            {
                onFailure(exception);
            }
            catch (Exception handlerFailure)
            {
                // A failing notification must not become a second unobserved failure.
                AppLog.Error(source + "-notification", handlerFailure);
            }
        }
    }
}
