using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>Confirms channel deletion. The library change only happens through the callback.</summary>
public sealed partial class ChannelDeleteViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<Task<ChannelSaveResult>> _delete;
    private readonly string? _titleOverride;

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
        : this(
            localization,
            channel?.DisplayName ?? throw new ArgumentNullException(nameof(channel)),
            channel?.Url ?? string.Empty,
            delete,
            titleOverride: null)
    {
    }

    private ChannelDeleteViewModel(
        ILocalizationService localization,
        string channelName,
        string url,
        Func<Task<ChannelSaveResult>> delete,
        string? titleOverride)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _delete = delete ?? throw new ArgumentNullException(nameof(delete));
        _titleOverride = titleOverride;

        ChannelName = channelName;
        Url = url;
    }

    public event EventHandler<bool>? CloseRequested;

    public string ChannelName { get; }

    public string Url { get; }

    public string Title => _titleOverride ??
        LocalizedFormat.Format(_localization, "Channel.DeleteTitle", ChannelName);

    public string Warning => _localization.Get("Channel.DeleteWarning");

    public string ConfirmLabel => _localization.Get("Channel.DeleteConfirm");

    /// <summary>
    /// Builds a confirmation for a multi-selection delete. The title, summary and accessible text
    /// state the exact count so the dialog can never be mistaken for a single-channel delete.
    /// </summary>
    public static ChannelDeleteViewModel ForChannels(
        ILocalizationService localization,
        IReadOnlyCollection<Channel> channels,
        Func<Task<ChannelSaveResult>> delete)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(delete);

        var count = channels.Count;
        var names = string.Join(
            ", ",
            channels.Select(channel => TextDirection.Isolate(channel.DisplayName)));
        var title = LocalizedFormat.Format(localization, "Channel.DeleteManyTitle", count);
        var summary = LocalizedFormat.Format(localization, "Channel.DeleteManySummary", count);
        return new ChannelDeleteViewModel(localization, names, summary, delete, title);
    }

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
