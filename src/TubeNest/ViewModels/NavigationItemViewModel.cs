using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TubeNest.ViewModels;

/// <summary>
/// One entry in the sidebar: All Channels, Favorites, a category, or the virtual
/// Uncategorized filter (<see cref="CategoryId"/> is <c>null</c>).
/// </summary>
public sealed partial class NavigationItemViewModel : ViewModelBase
{
    private readonly Action<NavigationItemViewModel> _onSelect;

    /// <param name="onEdit">Optional callback; only custom categories provide it.</param>
    /// <param name="onDelete">Optional callback; only custom categories provide it.</param>
    public NavigationItemViewModel(
        NavigationKind kind,
        string? categoryId,
        Action<NavigationItemViewModel> onSelect,
        Action<NavigationItemViewModel>? onEdit = null,
        Action<NavigationItemViewModel>? onDelete = null)
    {
        Kind = kind;
        CategoryId = categoryId;
        _onSelect = onSelect ?? throw new ArgumentNullException(nameof(onSelect));
        SelectCommand = new RelayCommand(() => _onSelect(this));

        if (onEdit is not null)
        {
            EditCommand = new RelayCommand(() => onEdit(this));
        }

        if (onDelete is not null)
        {
            DeleteCommand = new RelayCommand(() => onDelete(this));
        }
    }

    public NavigationKind Kind { get; }

    /// <summary>Category ID, or <c>null</c> for All Channels, Favorites and Uncategorized.</summary>
    public string? CategoryId { get; }

    /// <summary>Selects this entry. The parent view model owns the actual navigation state.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Opens the editor. Present only for custom categories.</summary>
    public IRelayCommand? EditCommand { get; }

    /// <summary>Opens the delete confirmation. Present only for custom categories.</summary>
    public IRelayCommand? DeleteCommand { get; }

    /// <summary>True for the virtual Uncategorized filter, which is not a catalog entry.</summary>
    public bool IsUncategorized => Kind == NavigationKind.Category && CategoryId is null;

    /// <summary>Localized label, refreshed when the language changes.</summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    /// <summary>Layout direction of the label, so Arabic and Hebrew category names read correctly.</summary>
    public FlowDirection DisplayNameFlowDirection => Helpers.TextDirection.FlowDirectionFor(DisplayName);

    partial void OnDisplayNameChanged(string value) =>
        OnPropertyChanged(nameof(DisplayNameFlowDirection));

    [ObservableProperty]
    private int _count;

    /// <summary>Spoken name combining the label and the live channel count.</summary>
    [ObservableProperty]
    private string _accessibleName = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Stable icon key, or <c>null</c> for entries without one.</summary>
    public string? IconKey { get; init; }

    /// <summary>Vector icon of the category, or <c>null</c> for entries without one.</summary>
    [ObservableProperty]
    private Geometry? _iconGeometry;

    [ObservableProperty]
    private bool _hasIcon;

    /// <summary>Custom color shown as a dot next to the icon.</summary>
    [ObservableProperty]
    private IBrush? _colorBrush;

    [ObservableProperty]
    private bool _hasColor;

    /// <summary>True when the category can be renamed and deleted (custom categories only).</summary>
    [ObservableProperty]
    private bool _canEdit;

    /// <summary>True for the applied built-in categories, which are reorderable but not editable.</summary>
    [ObservableProperty]
    private bool _isBuiltIn;

    [ObservableProperty]
    private bool _canDelete;

    /// <summary>True for catalog entries that can be dragged; never for the fixed entries.</summary>
    [ObservableProperty]
    private bool _canReorder;

    /// <summary>Localized explanation shown when dragging is unavailable in the active sort.</summary>
    [ObservableProperty]
    private string? _reorderTooltip;

    /// <summary>True while a channel is dragged over this category as a move target.</summary>
    [ObservableProperty]
    private bool _isDropTarget;

    [ObservableProperty]
    private bool _showDropBefore;

    [ObservableProperty]
    private bool _showDropAfter;
}
