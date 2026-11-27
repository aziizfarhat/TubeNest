using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Models;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>Confirms channel deletion. The library change only happens through the callback.</summary>
public sealed partial class ChannelDeleteViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<Task<ChannelSaveResult>> _delete;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _isDeleting;

    public ChannelDeleteViewModel(
        ILocalizationService localization,
        Channel channel,
        Func<Task<ChannelSaveResult>> delete)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        ArgumentNullException.ThrowIfNull(channel);
        _delete = delete ?? throw new ArgumentNullException(nameof(delete));

        ChannelName = channel.DisplayName;
        Url = channel.Url;
    }

    public event EventHandler<bool>? CloseRequested;

    public string ChannelName { get; }

    public string Url { get; }

    public string Title => string.Format(
        CultureInfo.CurrentCulture,
        _localization.Get("Channel.DeleteTitle"),
        ChannelName);

    public string Warning => _localization.Get("Channel.DeleteWarning");

    public string ConfirmLabel => _localization.Get("Channel.DeleteConfirm");

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (IsDeleting)
        {
            return;
        }

        IsDeleting = true;
        try
        {
            var result = await _delete().ConfigureAwait(true);
            if (result.IsSuccess)
            {
                CloseRequested?.Invoke(this, true);
                return;
            }

            ErrorMessage = _localization.Get(result.Error switch
            {
                ChannelValidationError.NotFound => "Channel.Error.NotFound",
                ChannelValidationError.SampleLocked => "Channel.Error.SampleLocked",
                _ => "Channel.Error.SaveFailed",
            });
            HasError = true;
        }
        finally
        {
            IsDeleting = false;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}
