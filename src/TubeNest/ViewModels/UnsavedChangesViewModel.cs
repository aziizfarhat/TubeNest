using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>Backs the close warning shown while an in-memory change has not reached the disk.</summary>
public sealed partial class UnsavedChangesViewModel : ViewModelBase
{
    private readonly string _stillUnsaved;

    public UnsavedChangesViewModel(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);

        Title = localization.Get("Storage.Close.Title");
        Body = localization.Get("Storage.Close.Message");
        RetryLabel = localization.Get("Storage.Unsaved.Retry");
        QuitLabel = localization.Get("Storage.Close.QuitAnyway");
        _stillUnsaved = localization.Get("Storage.Close.StillUnsaved");
    }

    public string Title { get; }

    public string Body { get; }

    public string RetryLabel { get; }

    public string QuitLabel { get; }

    [ObservableProperty]
    private bool _isRetrying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    /// <summary>True after a retry failed and there is an explanation to show.</summary>
    public bool HasStatus => Status.Length > 0;

    /// <summary>Explains that the retry did not reach the disk; the dialog stays open.</summary>
    public void ShowStillUnsaved() => Status = _stillUnsaved;
}
