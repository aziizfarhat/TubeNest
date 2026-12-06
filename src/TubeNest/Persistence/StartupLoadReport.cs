namespace TubeNest.Persistence;

/// <summary>
/// What each persisted document looked like when the process started. The report is filled while
/// the composition root loads the files and is then read by the startup recovery flow and by the
/// shared status monitor. A failed channel or category load blocks the main window: nothing may
/// overwrite the unreadable file until the user retries successfully.
/// </summary>
public sealed class StartupLoadReport
{
    /// <summary>Health of <c>channels.json</c>.</summary>
    public StoreLoadStatus Channels { get; set; } = StoreLoadStatus.Unknown;

    /// <summary>Health of <c>categories.json</c>.</summary>
    public StoreLoadStatus Categories { get; set; } = StoreLoadStatus.Unknown;

    /// <summary>Health of <c>settings.json</c>.</summary>
    public StoreLoadStatus Settings { get; set; } = StoreLoadStatus.Unknown;

    /// <summary>Health of <c>secrets.json</c>.</summary>
    public StoreLoadStatus Secrets { get; set; } = StoreLoadStatus.Unknown;

    /// <summary>True when the application must not show its main window yet.</summary>
    public bool IsBlocked =>
        Channels == StoreLoadStatus.Failed || Categories == StoreLoadStatus.Failed;

    /// <summary>True when at least one store was repaired from a backup.</summary>
    public bool HasRecoveredData =>
        Channels == StoreLoadStatus.Recovered || Categories == StoreLoadStatus.Recovered;

    /// <summary>Localization keys describing non-blocking load notices, in display order.</summary>
    public IReadOnlyList<string> NoticeKeys()
    {
        var keys = new List<string>(3);
        if (Channels == StoreLoadStatus.Recovered)
        {
            keys.Add("Storage.Notice.ChannelsRecovered");
        }

        if (Categories == StoreLoadStatus.Recovered)
        {
            keys.Add("Storage.Notice.CategoriesRecovered");
        }

        if (Settings == StoreLoadStatus.Failed || Settings == StoreLoadStatus.Recovered)
        {
            keys.Add("Storage.Notice.Settings");
        }

        if (Secrets == StoreLoadStatus.Failed || Secrets == StoreLoadStatus.Recovered)
        {
            keys.Add("Storage.Notice.Secrets");
        }

        return keys;
    }
}
