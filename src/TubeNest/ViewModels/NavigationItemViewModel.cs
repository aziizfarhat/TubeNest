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

    public NavigationItemViewModel(NavigationKind kind, string? categoryId, Action<NavigationItemViewModel> onSelect)
    {
        Kind = kind;
        CategoryId = categoryId;
        _onSelect = onSelect ?? throw new ArgumentNullException(nameof(onSelect));
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public NavigationKind Kind { get; }

    /// <summary>Category ID, or <c>null</c> for All Channels, Favorites and Uncategorized.</summary>
    public string? CategoryId { get; }

    /// <summary>Selects this entry. The parent view model owns the actual navigation state.</summary>
    public IRelayCommand SelectCommand { get; }

    /// <summary>Localized label, refreshed when the language changes.</summary>
    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private int _count;

    [ObservableProperty]
    private bool _isSelected;
}
