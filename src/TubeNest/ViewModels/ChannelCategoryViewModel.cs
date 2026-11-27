using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>Moves a channel to another category without opening the full editor.</summary>
public sealed partial class ChannelCategoryViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<string?, Task<ChannelSaveResult>> _save;

    [ObservableProperty]
    private ChannelCategoryOption? _selectedCategory;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _isSaving;

    public ChannelCategoryViewModel(
        ILocalizationService localization,
        IReadOnlyList<ChannelCategoryOption> categories,
        string? currentCategoryId,
        string channelName,
        Func<string?, Task<ChannelSaveResult>> save)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        ArgumentNullException.ThrowIfNull(categories);
        _save = save ?? throw new ArgumentNullException(nameof(save));

        Categories = categories;
        ChannelName = channelName;
        SelectedCategory = categories.FirstOrDefault(option =>
                              string.Equals(option.Id, currentCategoryId, StringComparison.Ordinal))
                          ?? categories.FirstOrDefault();
    }

    public event EventHandler<bool>? CloseRequested;

    public IReadOnlyList<ChannelCategoryOption> Categories { get; }

    public string ChannelName { get; }

    public string Title => _localization.Get("Channel.ChangeCategory");

    public string SaveLabel => _localization.Get("Channel.Save");

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsSaving)
        {
            return;
        }

        IsSaving = true;
        try
        {
            var result = await _save(SelectedCategory?.Id).ConfigureAwait(true);
            if (result.IsSuccess)
            {
                CloseRequested?.Invoke(this, true);
                return;
            }

            ErrorMessage = _localization.Get(result.Error switch
            {
                ChannelValidationError.CategoryNotFound => "Channel.Error.Category",
                ChannelValidationError.SampleLocked => "Channel.Error.SampleLocked",
                ChannelValidationError.NotFound => "Channel.Error.NotFound",
                _ => "Channel.Error.SaveFailed",
            });
            HasError = true;
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}
