namespace TubeNest.Infrastructure;

/// <summary>
/// Optional guard that makes an off-UI-thread mutation of an observable model fail loudly.
/// </summary>
/// <remarks>
/// Production leaves the guard disabled so no diagnostic can change runtime behaviour. Tests
/// enable it with a probe (for example <c>Dispatcher.UIThread.CheckAccess</c>) and then run the
/// main flows; any collection update that escaped <see cref="IUiDispatcher"/> throws immediately
/// instead of corrupting Avalonia's binding state later.
/// </remarks>
public static class UiThreadDiagnostics
{
    private static Func<bool>? _probe;

    /// <summary>True while a probe is installed.</summary>
    public static bool IsEnabled => Volatile.Read(ref _probe) is not null;

    public static void Enable(Func<bool> isUiThread)
    {
        ArgumentNullException.ThrowIfNull(isUiThread);
        Volatile.Write(ref _probe, isUiThread);
    }

    public static void Disable() => Volatile.Write(ref _probe, null);

    /// <summary>Throws when the guard is enabled and the caller is not on the UI thread.</summary>
    public static void AssertOnUiThread(string operation)
    {
        var probe = Volatile.Read(ref _probe);
        if (probe is null || probe())
        {
            return;
        }

        throw new InvalidOperationException(
            $"UI-bound state was mutated off the UI thread: {operation}. " +
            "Marshal the continuation through IUiDispatcher.");
    }
}
