using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Persistence;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Blocking startup screen shown when <c>channels.json</c> or <c>categories.json</c> exists but
/// cannot be read. It explains that nothing was overwritten, offers a retry, opens the data
/// folder and can quit. The main window is never created until a retry loads the files.
/// </summary>
public sealed partial class StorageRecoveryViewModel : ViewModelBase
{
    private readonly string _stillUnreadable;

    public StorageRecoveryViewModel(
        ILocalizationService localization,
        StartupLoadReport report,
        string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        Title = localization.Get("Storage.Recovery.Title");
        DataFolderLabel = localization.Get("Storage.Recovery.DataFolder");
        RetryLabel = localization.Get("Storage.Recovery.Retry");
        OpenFolderLabel = localization.Get("Storage.Recovery.OpenFolder");
        QuitLabel = localization.Get("Storage.Recovery.Quit");
        _stillUnreadable = localization.Get("Storage.Recovery.StillUnreadable");
        DataDirectory = dataDirectory;

        var parts = new List<string>(3);
        if (report.Channels == StoreLoadStatus.Failed)
        {
            parts.Add(localization.Get("Storage.Recovery.ChannelsUnreadable"));
        }

        if (report.Categories == StoreLoadStatus.Failed)
        {
            parts.Add(localization.Get("Storage.Recovery.CategoriesUnreadable"));
        }

        parts.Add(localization.Get("Storage.Recovery.NothingOverwritten"));
        Body = string.Join(Environment.NewLine + Environment.NewLine, parts);
    }

    public string Title { get; }

    public string Body { get; }

    public string DataFolderLabel { get; }

    public string DataDirectory { get; }

    public string RetryLabel { get; }

    public string OpenFolderLabel { get; }

    public string QuitLabel { get; }

    [ObservableProperty]
    private bool _isRetrying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    /// <summary>True after a retry also failed and there is an explanation to show.</summary>
    public bool HasStatus => Status.Length > 0;

    /// <summary>Raised when the user asks to load the files again.</summary>
    public event EventHandler? RetryRequested;

    /// <summary>Raised when the user closes the application.</summary>
    public event EventHandler? QuitRequested;

    public void RequestRetry() => RetryRequested?.Invoke(this, EventArgs.Empty);

    public void RequestQuit() => QuitRequested?.Invoke(this, EventArgs.Empty);

    public void ShowStillUnreadable() => Status = _stillUnreadable;
}
