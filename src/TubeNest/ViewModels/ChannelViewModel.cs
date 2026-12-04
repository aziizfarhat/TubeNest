using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Display wrapper for a <see cref="Channel"/>. The same instance is shown by both the
/// grid and the list view, so selection and content never diverge.
/// </summary>
public sealed partial class ChannelViewModel : ViewModelBase
{
    private readonly IChannelInteraction? _interaction;
    private readonly ILocalizationService? _localization;
    private readonly IAvatarImageProvider? _avatars;
    private readonly string? _thumbnailPath;
    private bool _avatarResolved;
    private Bitmap? _avatar;

    public ChannelViewModel(
        Channel channel,
        IChannelInteraction? interaction = null,
        IAvatarImageProvider? avatars = null,
        ILocalizationService? localization = null)
    {
        Channel = channel ?? throw new ArgumentNullException(nameof(channel));
        _interaction = interaction;
        _localization = localization;
        _avatars = avatars;
        _thumbnailPath = channel.ThumbnailPath;

        CanModify = !channel.IsSample;

        OpenCommand = new RelayCommand(
            () => _interaction?.Open(this),
            () => CanModify && _interaction is not null && !IsInMultiSelection);

        CopyUrlCommand = new RelayCommand(
            () => _interaction?.CopyUrl(this),
            () => CanModify && _interaction is not null && !IsInMultiSelection);

        EditCommand = new RelayCommand(
            () => _interaction?.Edit(this),
            () => CanModify && _interaction is not null && !IsInMultiSelection);

        ChangeCategoryCommand = new RelayCommand(
            () => _interaction?.ChangeCategory(this),
            () => CanModify && _interaction is not null);

        ToggleFavoriteCommand = new RelayCommand(
            () => _interaction?.ToggleFavorite(this),
            () => CanModify && _interaction is not null);

        DeleteCommand = new RelayCommand(
            () => _interaction?.Delete(this),
            () => CanModify && _interaction is not null);

        RefreshMetadataCommand = new RelayCommand(
            () => _interaction?.RefreshMetadata(this),
            () => CanModify && _interaction is not null && !IsRefreshing && !IsInMultiSelection);

        MoveUpCommand = new RelayCommand(
            () => _interaction?.MoveUp(this),
            () => CanModify && _interaction is not null && CanMoveUp);

        MoveDownCommand = new RelayCommand(
            () => _interaction?.MoveDown(this),
            () => CanModify && _interaction is not null && CanMoveDown);
    }

    public Channel Channel { get; }

    public string DisplayName => Channel.DisplayName;

    public string? Handle => Channel.Handle;

    /// <summary>Layout direction of the display name, so Arabic and Hebrew read correctly.</summary>
    public FlowDirection DisplayNameFlowDirection => TextDirection.FlowDirectionFor(DisplayName);

    /// <summary>Layout direction of the handle, which may be Arabic even when the name is Latin.</summary>
    public FlowDirection HandleFlowDirection => TextDirection.FlowDirectionFor(Handle);

    public bool IsFavorite => Channel.IsFavorite;

    /// <summary>Localized label for the favorite menu item, which switches with the state.</summary>
    public string FavoriteActionLabel => _localization?.Get(
        IsFavorite ? "Channel.RemoveFromFavorites" : "Channel.AddToFavorites")
        ?? string.Empty;

    /// <summary>
    /// Spoken name of a card or row: channel, category and favorite state. Screen readers get
    /// the same information the visual card shows without relying on color.
    /// </summary>
    public string AccessibleName
    {
        get
        {
            if (_localization is null)
            {
                return DisplayName;
            }

            var key = IsFavorite ? "Channel.AccessibleName.Favorite" : "Channel.AccessibleName";
            var name = LocalizedFormat.Format(
                _localization,
                key,
                TextDirection.Isolate(DisplayName),
                TextDirection.Isolate(CategoryName));
            return IsSelected
                ? name + _localization.Get("Channel.AccessibleName.SelectedSuffix")
                : name;
        }
    }

    /// <summary>Re-reads localized labels after a language change.</summary>
    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(FavoriteActionLabel));
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(SingleActionDisabledTooltip));
        OnPropertyChanged(nameof(RefreshMetadataTooltip));
        OnPropertyChanged(nameof(DropCountLabel));
        OnPropertyChanged(nameof(DisplayNameFlowDirection));
        OnPropertyChanged(nameof(HandleFlowDirection));
        OnPropertyChanged(nameof(CategoryNameFlowDirection));
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
    }

    /// <summary>True for development sample channels, whose actions are disabled.</summary>
    public bool IsSample => Channel.IsSample;

    /// <summary>False for sample channels: they are not real data and cannot be edited or deleted.</summary>
    public bool CanModify { get; }

    /// <summary>First letter or digit of the display name, used by the avatar placeholder.</summary>
    public string Initial => ComputeInitial(Channel.DisplayName);

    /// <summary>
    /// Decoded cached avatar, or <c>null</c> when the channel uses the letter placeholder.
    /// Decoding is lazy: a view model that is never displayed never opens or decodes an image,
    /// which keeps a 2,000-channel library cheap to build.
    /// </summary>
    public Bitmap? Avatar
    {
        get
        {
            if (!_avatarResolved)
            {
                _avatarResolved = true;
                _avatar = _avatars?.Get(_thumbnailPath);
            }

            return _avatar;
        }
    }

    public bool HasAvatar => Avatar is not null;

    /// <summary>Localized category name, assigned by the parent view model.</summary>
    [ObservableProperty]
    private string _categoryName = string.Empty;

    /// <summary>Layout direction of the localized category name.</summary>
    public FlowDirection CategoryNameFlowDirection => TextDirection.FlowDirectionFor(CategoryName);

    partial void OnCategoryNameChanged(string value)
    {
        OnPropertyChanged(nameof(AccessibleName));
        OnPropertyChanged(nameof(CategoryNameFlowDirection));
    }

    /// <summary>True for a channel in the shared selection set. Drives the selection visuals in both views.</summary>
    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(AccessibleName));
    }

    /// <summary>
    /// True when several channels are selected and this one belongs to that selection. Single-target
    /// actions are disabled with an explanation; group-capable actions stay available.
    /// </summary>
    [ObservableProperty]
    private bool _isInMultiSelection;

    partial void OnIsInMultiSelectionChanged(bool value)
    {
        OpenCommand.NotifyCanExecuteChanged();
        CopyUrlCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
        RefreshMetadataCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanRunSingleAction));
        OnPropertyChanged(nameof(SingleActionDisabledTooltip));
        OnPropertyChanged(nameof(RefreshMetadataTooltip));
    }

    /// <summary>True when this item can use Open, Copy URL, Edit or Refresh metadata.</summary>
    public bool CanRunSingleAction => !IsInMultiSelection;

    /// <summary>Localized explanation shown when a single-target action is disabled by a group selection.</summary>
    public string SingleActionDisabledTooltip => IsInMultiSelection
        ? _localization?.Get("Selection.SingleActionDisabled") ?? string.Empty
        : string.Empty;

    /// <summary>
    /// The refresh menu keeps its normal hint for one channel and swaps to the group explanation
    /// when several are selected.
    /// </summary>
    public string RefreshMetadataTooltip => IsInMultiSelection
        ? _localization?.Get("Selection.SingleActionDisabled") ?? string.Empty
        : _localization?.Get("Tooltip.RefreshMetadata") ?? string.Empty;

    /// <summary>True while a metadata refresh is running for this channel.</summary>
    [ObservableProperty]
    private bool _isRefreshing;

    partial void OnIsRefreshingChanged(bool value) => RefreshMetadataCommand.NotifyCanExecuteChanged();

    /// <summary>
    /// True when this card may be reordered by drag-and-drop: a real channel in the Personalized
    /// order. Dragging it to a sidebar category is still possible while this is false.
    /// </summary>
    [ObservableProperty]
    private bool _canReorder;

    /// <summary>Localized tooltip explaining why reordering is or is not available.</summary>
    [ObservableProperty]
    private string _reorderTooltip = string.Empty;

    /// <summary>True when a keyboard or menu action can move this item one place up.</summary>
    [ObservableProperty]
    private bool _canMoveUp;

    /// <summary>True when a keyboard or menu action can move this item one place down.</summary>
    [ObservableProperty]
    private bool _canMoveDown;

    partial void OnCanMoveUpChanged(bool value) => MoveUpCommand.NotifyCanExecuteChanged();

    partial void OnCanMoveDownChanged(bool value) => MoveDownCommand.NotifyCanExecuteChanged();

    /// <summary>True while this card or row is being dragged; it is dimmed for feedback.</summary>
    [ObservableProperty]
    private bool _isDragging;

    /// <summary>
    /// True for the transient ghost shown in the drop slot. The ghost reuses a channel's display
    /// data but is never part of <see cref="MainWindowViewModel.VisibleChannels"/> and is never
    /// persisted; the card/row template draws an accent outline instead of the normal content.
    /// </summary>
    [ObservableProperty]
    private bool _isDropPlaceholder;

    /// <summary>How many selected channels the single ghost represents. One for a normal drag.</summary>
    [ObservableProperty]
    private int _dropCount = 1;

    partial void OnDropCountChanged(int value)
    {
        OnPropertyChanged(nameof(ShowDropCount));
        OnPropertyChanged(nameof(DropCountLabel));
    }

    /// <summary>True when the ghost groups several channels and shows a count badge.</summary>
    public bool ShowDropCount => IsDropPlaceholder && DropCount > 1;

    /// <summary>Localized multiplier badge such as <c>×3</c>.</summary>
    public string DropCountLabel => _localization is null
        ? "×" + DropCount
        : LocalizedFormat.Format(_localization, "Selection.DropCount", DropCount);

    public IRelayCommand OpenCommand { get; }

    public IRelayCommand CopyUrlCommand { get; }

    public IRelayCommand EditCommand { get; }

    public IRelayCommand ChangeCategoryCommand { get; }

    public IRelayCommand ToggleFavoriteCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public IRelayCommand RefreshMetadataCommand { get; }

    public IRelayCommand MoveUpCommand { get; }

    public IRelayCommand MoveDownCommand { get; }

    private static string ComputeInitial(string value)
    {
        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                return char.ToUpperInvariant(character).ToString();
            }
        }

        return string.Empty;
    }
}
