using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// One field that a refresh would replace, formatted for display. Long descriptions are shortened
/// so the confirmation stays readable; the applied value is never truncated.
/// </summary>
public sealed class ChannelRefreshChangeViewModel
{
    public ChannelRefreshChangeViewModel(
        string fieldLabel,
        string currentValue,
        string newValue)
    {
        FieldLabel = fieldLabel;
        CurrentValue = currentValue;
        NewValue = newValue;
    }

    public string FieldLabel { get; }

    public string CurrentValue { get; }

    public string NewValue { get; }
}

/// <summary>
/// Confirms replacing existing channel values with fresh API values. It only reports the user's
/// choice; the refresh is applied by the caller after confirmation.
/// </summary>
public sealed partial class ChannelRefreshViewModel : ViewModelBase
{
    /// <summary>Longest value shown in the dialog before it is shortened with an ellipsis.</summary>
    public const int MaxValueLength = 160;

    private readonly ILocalizationService _localization;

    public ChannelRefreshViewModel(
        ILocalizationService localization,
        ChannelRefreshPreview preview)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        ArgumentNullException.ThrowIfNull(preview);

        ChannelName = preview.ChannelName;
        Changes = preview.Changes
            .Select(change => new ChannelRefreshChangeViewModel(
                _localization.Get(FieldLabelKey(change.Field)),
                Shorten(change.CurrentValue),
                Shorten(change.NewValue)))
            .ToArray();
    }

    public event EventHandler<bool>? CloseRequested;

    public string ChannelName { get; }

    public IReadOnlyList<ChannelRefreshChangeViewModel> Changes { get; }

    public string Title => string.Format(
        CultureInfo.CurrentCulture,
        _localization.Get("Channel.RefreshConfirmTitle"),
        ChannelName);

    public string Intro => _localization.Get("Channel.RefreshConfirmIntro");

    public string ConfirmLabel => _localization.Get("Channel.RefreshConfirm");

    private static string FieldLabelKey(ChannelRefreshField field) => field switch
    {
        ChannelRefreshField.Name => "Channel.FieldName",
        ChannelRefreshField.Description => "Channel.FieldDescription",
        ChannelRefreshField.Handle => "Channel.FieldHandle",
        ChannelRefreshField.ChannelId => "Channel.FieldChannelId",
        _ => "Channel.FieldName",
    };

    /// <summary>Shortens a long value at a word boundary when one is reasonably close to the limit.</summary>
    internal static string Shorten(string value)
    {
        if (value.Length <= MaxValueLength)
        {
            return value;
        }

        var limit = MaxValueLength - 1;
        var boundary = value.LastIndexOf(' ', limit);
        if (boundary < MaxValueLength / 2)
        {
            boundary = limit;
        }

        return string.Concat(value.AsSpan(0, boundary).TrimEnd(), "…");
    }

    [RelayCommand]
    private void Confirm() => CloseRequested?.Invoke(this, true);

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}
