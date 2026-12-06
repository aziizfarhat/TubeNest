using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Notifications;

namespace TubeNest.ViewModels;

/// <summary>
/// Drives the application shell: sidebar navigation, the visible channel set, the
/// grid/list presentation and selection.
/// </summary>
/// <remarks>
/// Category management is delegated to <see cref="CategoryManager"/> through events; this view
/// model only rebuilds the sidebar when the catalog changes. Channel actions that belong to
/// later phases stay disabled in the UI rather than being simulated here.
/// </remarks>
public sealed partial class MainWindowViewModel : ViewModelBase, IDisposable, IChannelInteraction
{
    private static readonly TimeSpan NotificationDisplayDuration = TimeSpan.FromSeconds(4);

    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly ILocalizationService _localization;
    private readonly ISettingsService _settings;
    private readonly ChannelManager? _channelManager;
    private readonly IAvatarImageProvider? _avatars;
    private readonly INotificationScheduler _notificationScheduler;
    private readonly PersistenceStatusMonitor? _persistenceStatus;
    private readonly StartupLoadReport? _startupLoad;
    private readonly List<ChannelViewModel> _allChannels = new();

    private ChannelViewModel? _dropPreviewChannel;
    private ChannelViewModel? _dropPlaceholder;
    private IReadOnlyList<ChannelViewModel>? _dropPreviewOrder;
    private IReadOnlyList<Guid> _dropPreviewMovedIds = Array.Empty<Guid>();
    private int _dropPreviewIndex = -1;

    // The single shared selection used by both the grid and the list. It is transient: a reload
    // rebuilds the view models and the ids are re-projected onto the new instances.
    private readonly HashSet<Guid> _selectedIds = new();
    private Guid? _selectionAnchorId;
    private bool _updatingSelection;

    private NavigationItemViewModel _selectedNavigation;
    private CancellationTokenSource? _notificationExpiry;
    private string? _notificationKey;
    private bool _disposed;
    private bool _syncingSettings;

    [ObservableProperty]
    private ChannelViewModel? _selectedChannel;

    [ObservableProperty]
    private LibraryViewMode _viewMode = LibraryViewMode.Grid;

    [ObservableProperty]
    private ChannelSortOption _sortOption = ChannelSortOption.Personalized;

    [ObservableProperty]
    private CategorySortOption _categorySort = CategorySortOption.Personalized;

    /// <summary>
    /// Number of cards per virtualized grid row. The window updates this when its width changes;
    /// it is clamped so a very wide or very narrow window never produces an invalid slice.
    /// </summary>
    [ObservableProperty]
    private int _gridColumns = 4;

    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>Sidebar category filter. Transient: never written to settings.</summary>
    [ObservableProperty]
    private string _categorySearchText = string.Empty;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _headerTitle = string.Empty;

    [ObservableProperty]
    private string _headerSubtitle = string.Empty;

    [ObservableProperty]
    private string _emptyTitle = string.Empty;

    [ObservableProperty]
    private string _emptyBody = string.Empty;

    [ObservableProperty]
    private string _notificationMessage = string.Empty;

    [ObservableProperty]
    private bool _hasNotification;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotificationSuccess))]
    [NotifyPropertyChangedFor(nameof(IsNotificationWarning))]
    [NotifyPropertyChangedFor(nameof(IsNotificationError))]
    private NotificationSeverity _notificationLevel = NotificationSeverity.Success;

    /// <summary>True while a channel, category or settings change has not reached the disk.</summary>
    [ObservableProperty]
    private bool _hasUnsavedChanges;

    public MainWindowViewModel(
        ChannelLibrary library,
        CategoryCatalog catalog,
        ILocalizationService localization,
        ISettingsService settings,
        bool isDevelopmentSeed = false,
        ChannelManager? channelManager = null,
        IAvatarImageProvider? avatars = null,
        INotificationScheduler? notificationScheduler = null,
        PersistenceStatusMonitor? persistenceStatus = null,
        StartupLoadReport? startupLoad = null)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _channelManager = channelManager;
        _avatars = avatars;
        _notificationScheduler = notificationScheduler ?? SystemNotificationScheduler.Instance;
        _persistenceStatus = persistenceStatus;
        _startupLoad = startupLoad;

        IsDevelopmentSeed = isDevelopmentSeed;

        // Restore the stored presentation without triggering a redundant save.
        _viewMode = settings.Current.DefaultView;
        _sortOption = settings.Current.SortOption;
        _categorySort = settings.Current.CategorySort;

        PrimaryNavigation = new[]
        {
            new NavigationItemViewModel(NavigationKind.AllChannels, null, SelectNavigation),
            new NavigationItemViewModel(NavigationKind.Favorites, null, SelectNavigation),
        };

        Categories = new ObservableCollection<NavigationItemViewModel>();
        BuildCategories();

        _selectedNavigation = PrimaryNavigation[0];
        _selectedNavigation.IsSelected = true;

        VisibleChannels = new ObservableCollection<ChannelViewModel>();
        VisibleGroups = new ObservableCollection<ChannelGroupViewModel>();
        GridRows = new ObservableCollection<LibraryRowViewModel>();
        ListRows = new ObservableCollection<LibraryRowViewModel>();

        _library.CollectionChanged += OnLibraryChanged;
        _localization.LanguageChanged += OnLanguageChanged;
        _catalog.Changed += OnCategoriesChanged;
        _settings.Changed += OnSettingsChanged;
        if (_channelManager is not null)
        {
            _channelManager.Changed += OnChannelsChanged;
        }

        if (_persistenceStatus is not null)
        {
            _persistenceStatus.Changed += OnPersistenceChanged;
        }

        UpdateLocalizedText();
        ReloadChannels();
        RefreshPersistenceState();
        ShowStartupNotices();
    }

    /// <summary>Raised when the user asks to open the settings dialog.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Raised when the user asks to open the About window.</summary>
    public event EventHandler? AboutRequested;

    /// <summary>Raised when the user clicks "Add channel".</summary>
    public event EventHandler? AddChannelRequested;

    /// <summary>Raised when a channel asks to be opened in the default browser.</summary>
    public event EventHandler<ChannelRequestedEventArgs>? OpenChannelRequested;

    /// <summary>Raised when a channel URL should be copied to the clipboard.</summary>
    public event EventHandler<ChannelRequestedEventArgs>? CopyChannelUrlRequested;

    /// <summary>Raised when a channel asks to be edited.</summary>
    public event EventHandler<ChannelRequestedEventArgs>? EditChannelRequested;

    /// <summary>Raised when a channel asks to change category.</summary>
    public event EventHandler<ChannelRequestedEventArgs>? ChangeChannelCategoryRequested;

    /// <summary>Raised when a channel asks to be deleted.</summary>
    public event EventHandler<ChannelRequestedEventArgs>? DeleteChannelRequested;

    /// <summary>Raised when the user clicks "Add category".</summary>
    public event EventHandler? AddCategoryRequested;

    /// <summary>Raised when a custom category asks to be edited.</summary>
    public event EventHandler<CategoryRequestedEventArgs>? EditCategoryRequested;

    /// <summary>Raised when a custom category asks to be deleted.</summary>
    public event EventHandler<CategoryRequestedEventArgs>? DeleteCategoryRequested;

    /// <summary>
    /// Asks the user to confirm replacing existing channel values with fresh API values. Refreshes
    /// that would overwrite nothing apply without calling this. When it is null, an overwrite is
    /// cancelled rather than applied silently.
    /// </summary>
    public Func<ChannelRefreshPreview, Task<bool>>? ConfirmRefreshOverwrite { get; set; }

    /// <summary>All Channels and Favorites, in display order.</summary>
    public IReadOnlyList<NavigationItemViewModel> PrimaryNavigation { get; }

    /// <summary>The catalog categories in display order, followed by the virtual Uncategorized filter.</summary>
    public ObservableCollection<NavigationItemViewModel> Categories { get; }

    /// <summary>
    /// The subset of <see cref="Categories"/> matching the sidebar filter, in the same order.
    /// <see cref="Categories"/> stays the source of truth for selection, ordering and channel drops.
    /// </summary>
    public ObservableCollection<NavigationItemViewModel> VisibleCategories { get; } = new();

    /// <summary>True when the sidebar category filter contains text.</summary>
    public bool HasCategorySearchText => !string.IsNullOrWhiteSpace(CategorySearchText);

    /// <summary>True while the sidebar category filter narrows the list.</summary>
    public bool IsCategorySearching => HasCategorySearchText;

    /// <summary>True when the filter hides every category, including Uncategorized.</summary>
    public bool ShowCategorySearchEmptyState => IsCategorySearching && VisibleCategories.Count == 0;

    /// <summary>Channels matching the current navigation filter. Shared by the grid and the list.</summary>
    public ObservableCollection<ChannelViewModel> VisibleChannels { get; }

    /// <summary>
    /// The visible channels grouped for presentation. It always holds at least one group; only the
    /// category sort produces several groups, each with a localized header.
    /// </summary>
    public ObservableCollection<ChannelGroupViewModel> VisibleGroups { get; }

    /// <summary>
    /// Flattened, virtualizable rows for the grid: optional category header followed by slices of
    /// <see cref="GridColumns"/> cards. The shell creates only the rows currently in view.
    /// </summary>
    public ObservableCollection<LibraryRowViewModel> GridRows { get; }

    /// <summary>Flattened, virtualizable rows for the list: one channel per row plus headers.</summary>
    public ObservableCollection<LibraryRowViewModel> ListRows { get; }

    /// <summary>
    /// Gap index of the active drop preview in <see cref="VisibleChannels"/>, or <c>-1</c> when no
    /// preview is shown. The ghost itself lives only in the presentation rows.
    /// </summary>
    public int DropPreviewIndex => _dropPreviewIndex;

    /// <summary>True while a channel drop preview is projected into the rows.</summary>
    public bool HasChannelDropPreview => _dropPlaceholder is not null;

    /// <summary>The transient ghost channel, exposed to tests through <c>InternalsVisibleTo</c>.</summary>
    internal ChannelViewModel? DropPlaceholder => _dropPlaceholder;

    /// <summary>Number of cells in the projected preview order (remaining channels plus one ghost).</summary>
    public int DropPreviewOrderCount => _dropPreviewOrder?.Count ?? 0;

    /// <summary>How many channels are in the shared selection set.</summary>
    public int SelectedCount => _selectedIds.Count;

    /// <summary>True when at least one channel is selected.</summary>
    public bool HasSelection => _selectedIds.Count > 0;

    /// <summary>True when more than one channel is selected, enabling the group actions.</summary>
    public bool HasMultipleSelection => _selectedIds.Count > 1;

    /// <summary>Localized "N selected" summary for the selection indicator.</summary>
    public string SelectionSummary => LocalizedFormat.Format(
        _localization,
        "Selection.Count",
        _selectedIds.Count);

    /// <summary>Selected channels in the current visible order, used by every group action.</summary>
    public IReadOnlyList<ChannelViewModel> SelectedChannels =>
        VisibleChannels.Where(channel => _selectedIds.Contains(channel.Channel.Id)).ToList();

    /// <summary>True when the channel id belongs to the shared selection set.</summary>
    public bool IsSelected(Guid channelId) => _selectedIds.Contains(channelId);

    /// <summary>True when the search box contains text (the clear button and no-results state).</summary>
    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>True while a search is narrowing the library.</summary>
    public bool IsSearching => HasSearchText;

    /// <summary>True in All Channels and Favorites, the only views that offer the category sort.</summary>
    public bool IsCategorySortAvailable =>
        _selectedNavigation.Kind is NavigationKind.AllChannels or NavigationKind.Favorites;

    public bool IsSortPersonalized => SortOption == ChannelSortOption.Personalized;

    public bool IsSortNameAscending => SortOption == ChannelSortOption.NameAscending;

    public bool IsSortNameDescending => SortOption == ChannelSortOption.NameDescending;

    public bool IsSortHandleAscending => SortOption == ChannelSortOption.HandleAscending;

    public bool IsSortHandleDescending => SortOption == ChannelSortOption.HandleDescending;

    public bool IsSortDateAddedNewest => SortOption == ChannelSortOption.DateAddedNewest;

    public bool IsSortDateAddedOldest => SortOption == ChannelSortOption.DateAddedOldest;

    public bool IsSortCategory => SortOption == ChannelSortOption.Category;

    /// <summary>Localized label of the active order, shown on the Sort button.</summary>
    public string SortLabel => _localization.Get(SortKey(SortOption));

    public bool IsCategorySortPersonalized => CategorySort == CategorySortOption.Personalized;

    public bool IsCategorySortNameAscending => CategorySort == CategorySortOption.NameAscending;

    public bool IsCategorySortNameDescending => CategorySort == CategorySortOption.NameDescending;

    /// <summary>Localized tooltip of the sidebar category sort button.</summary>
    public string CategorySortTooltip => _localization.Get("Tooltip.SortCategories");

    /// <summary>True when the app is running with development sample data (Debug builds only).</summary>
    public bool IsDevelopmentSeed { get; }

    /// <summary>True when manual channel management is available (always in the real app).</summary>
    public bool CanManageChannels => _channelManager is not null;

    /// <summary>
    /// True when card-to-card reordering is available: the Personalized order and a live manager.
    /// Dragging to a sidebar category remains available in every sort.
    /// </summary>
    public bool CanReorderChannels => IsSortPersonalized && _channelManager is not null;

    public bool IsNotificationSuccess => NotificationLevel == NotificationSeverity.Success;

    public bool IsNotificationWarning => NotificationLevel == NotificationSeverity.Warning;

    public bool IsNotificationError => NotificationLevel == NotificationSeverity.Error;

    /// <summary>
    /// The pending auto-dismiss task, exposed to tests through <c>InternalsVisibleTo</c> so the
    /// notification can be awaited without relying on wall-clock timing.
    /// </summary>
    internal Task? PendingNotificationExpiry { get; private set; }

    public NavigationItemViewModel SelectedNavigation => _selectedNavigation;

    public bool IsGridView => ViewMode == LibraryViewMode.Grid;

    public bool IsListView => ViewMode == LibraryViewMode.List;

    /// <summary>True when the active interface language is written right-to-left.</summary>
    public bool IsRightToLeft => _localization.CurrentLanguageInfo.IsRightToLeft;

    public bool ShowEmptyState => IsEmpty;

    public bool ShowGrid => !IsEmpty && ViewMode == LibraryViewMode.Grid;

    public bool ShowList => !IsEmpty && ViewMode == LibraryViewMode.List;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelNotificationExpiry();
        _library.CollectionChanged -= OnLibraryChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
        _catalog.Changed -= OnCategoriesChanged;
        _settings.Changed -= OnSettingsChanged;
        if (_channelManager is not null)
        {
            _channelManager.Changed -= OnChannelsChanged;
        }

        if (_persistenceStatus is not null)
        {
            _persistenceStatus.Changed -= OnPersistenceChanged;
        }
    }

    [RelayCommand]
    private void SetGridView() => ViewMode = LibraryViewMode.Grid;

    [RelayCommand]
    private void SetListView() => ViewMode = LibraryViewMode.List;

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private void SortPersonalized() => SelectSort(ChannelSortOption.Personalized);

    [RelayCommand]
    private void SortByNameAscending() => SelectSort(ChannelSortOption.NameAscending);

    [RelayCommand]
    private void SortByNameDescending() => SelectSort(ChannelSortOption.NameDescending);

    [RelayCommand]
    private void SortByHandleAscending() => SelectSort(ChannelSortOption.HandleAscending);

    [RelayCommand]
    private void SortByHandleDescending() => SelectSort(ChannelSortOption.HandleDescending);

    [RelayCommand]
    private void SortByDateAddedNewest() => SelectSort(ChannelSortOption.DateAddedNewest);

    [RelayCommand]
    private void SortByDateAddedOldest() => SelectSort(ChannelSortOption.DateAddedOldest);

    [RelayCommand]
    private void SortByCategory() => SelectSort(ChannelSortOption.Category);

    [RelayCommand]
    private void SortCategoriesPersonalized() => CategorySort = CategorySortOption.Personalized;

    [RelayCommand]
    private void SortCategoriesNameAscending() => CategorySort = CategorySortOption.NameAscending;

    [RelayCommand]
    private void SortCategoriesNameDescending() => CategorySort = CategorySortOption.NameDescending;

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenAbout() => AboutRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void AddChannel() => AddChannelRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void AddCategory() => AddCategoryRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void DismissNotification()
    {
        CancelNotificationExpiry();
        HasNotification = false;
        NotificationMessage = string.Empty;
        _notificationKey = null;
    }

    /// <summary>Queues the newest full snapshot of every store after a failed write.</summary>
    [RelayCommand]
    private async Task RetrySavesAsync()
    {
        if (_persistenceStatus is null)
        {
            return;
        }

        try
        {
            await _persistenceStatus.RetryAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        RefreshPersistenceState();
    }

    /// <summary>Finds a channel by id, using the live library so dialogs always see current values.</summary>
    public Channel? FindChannel(Guid id) => _library.FirstOrDefault(channel => channel.Id == id);

    /// <summary>
    /// Reorders a real channel relative to a visible neighbour. The visible subset of the current
    /// filter is permuted inside the one global rank, so hidden channels keep their relative order.
    /// Any other sort is a read-only projection and rejects the drop.
    /// </summary>
    public bool ReorderChannel(Guid movedId, Guid targetId, bool placeAfter)
    {
        if (!CanReorderChannels)
        {
            return false;
        }

        var visibleIds = VisibleChannels
            .Where(item => item.CanModify)
            .Select(item => item.Channel.Id)
            .ToHashSet();

        return _channelManager!.Reorder(movedId, targetId, placeAfter, visibleIds).IsSuccess;
    }

    /// <summary>
    /// Projects one ghost into the presentation rows at <paramref name="slot"/>. The slot is an
    /// index in the visible sequence with the dragged channels removed; the ghost occupies exactly
    /// one cell and the same index is written by <see cref="CompleteChannelDropPreview"/>. Nothing
    /// persisted changes and <see cref="VisibleChannels"/> keeps its full order.
    /// </summary>
    public bool ShowChannelDropPreview(Guid movedId, int slot) =>
        ShowChannelDropPreview(new[] { movedId }, slot);

    /// <summary>
    /// Projects a group drag: the moved channels are removed from the displayed layout, one ghost
    /// with a count badge is inserted at <paramref name="slot"/>, and every other channel keeps its
    /// relative order. Calling this again with the same slot is a no-op so a stationary pointer
    /// never rebuilds the rows.
    /// </summary>
    public bool ShowChannelDropPreview(IReadOnlyCollection<Guid> movedIds, int slot)
    {
        ArgumentNullException.ThrowIfNull(movedIds);

        if (!CanReorderChannels || _channelManager is null)
        {
            return false;
        }

        var movedSet = new HashSet<Guid>(movedIds);
        if (movedSet.Count == 0)
        {
            return false;
        }

        var moved = VisibleChannels
            .Where(channel => movedSet.Contains(channel.Channel.Id))
            .ToList();
        if (moved.Count != movedSet.Count || moved.Any(channel => !channel.CanModify))
        {
            return false;
        }

        var rest = VisibleChannels
            .Where(channel => !movedSet.Contains(channel.Channel.Id))
            .ToList();
        slot = Math.Clamp(slot, 0, rest.Count);

        // A drop needs at least one real neighbour to order against; a library made only of
        // development samples must stay fixed.
        if (!rest.Any(channel => channel.CanModify))
        {
            return false;
        }

        var orderedMovedIds = moved.Select(channel => channel.Channel.Id).ToArray();
        if (_dropPlaceholder is not null &&
            _dropPreviewIndex == slot &&
            _dropPreviewMovedIds.SequenceEqual(orderedMovedIds))
        {
            return true;
        }

        var sameGroup = _dropPlaceholder is not null &&
                        _dropPreviewMovedIds.Count == orderedMovedIds.Length &&
                        _dropPreviewMovedIds.All(movedSet.Contains);

        if (!sameGroup)
        {
            ResetDropPreviewState();
        }

        if (_dropPlaceholder is null)
        {
            var first = moved[0];
            _dropPlaceholder = new ChannelViewModel(
                first.Channel,
                interaction: null,
                avatars: _avatars,
                localization: _localization)
            {
                IsDropPlaceholder = true,
                CanReorder = false,
                CategoryName = first.CategoryName,
            };
        }

        _dropPlaceholder.DropCount = moved.Count;
        _dropPreviewChannel = moved[0];
        _dropPreviewMovedIds = orderedMovedIds;
        _dropPreviewIndex = slot;

        var order = new List<ChannelViewModel>(rest.Count + 1);
        order.AddRange(rest.Take(slot));
        order.Add(_dropPlaceholder);
        order.AddRange(rest.Skip(slot));
        _dropPreviewOrder = order;
        RebuildRows();

        OnPropertyChanged(nameof(DropPreviewIndex));
        OnPropertyChanged(nameof(DropPreviewOrderCount));
        OnPropertyChanged(nameof(HasChannelDropPreview));
        return true;
    }

    /// <summary>Removes the ghost and restores the exact pre-drag rows. Idempotent.</summary>
    public void ClearChannelDropPreview()
    {
        if (_dropPlaceholder is null && _dropPreviewOrder is null && _dropPreviewIndex < 0)
        {
            return;
        }

        ResetDropPreviewState();
        RebuildRows();
    }

    /// <summary>
    /// Writes the slot the ghost was showing, using the same shared definition as the preview. The
    /// presentation ghost is removed first so the reorder refresh cannot observe a mixed preview.
    /// </summary>
    public bool CompleteChannelDropPreview()
    {
        if (_channelManager is null ||
            !CanReorderChannels ||
            _dropPreviewMovedIds.Count == 0 ||
            _dropPreviewIndex < 0)
        {
            ClearChannelDropPreview();
            return false;
        }

        var movedIds = _dropPreviewMovedIds;
        var slot = _dropPreviewIndex;
        var visibleIds = VisibleChannels.Select(channel => channel.Channel.Id).ToList();
        ClearChannelDropPreview();

        return _channelManager.MoveChannelsToSlot(movedIds, slot, visibleIds).IsSuccess;
    }

    private void ResetDropPreviewState()
    {
        if (_dropPlaceholder is not null)
        {
            _dropPlaceholder.IsDropPlaceholder = false;
        }

        _dropPlaceholder = null;
        _dropPreviewChannel = null;
        _dropPreviewOrder = null;
        _dropPreviewMovedIds = Array.Empty<Guid>();
        _dropPreviewIndex = -1;

        OnPropertyChanged(nameof(DropPreviewIndex));
        OnPropertyChanged(nameof(DropPreviewOrderCount));
        OnPropertyChanged(nameof(HasChannelDropPreview));
    }

    /// <summary>
    /// Moves a channel one place through the visible order. It reuses the drag-and-drop reorder
    /// path, so keyboard moves and drops share rank persistence and validation.
    /// </summary>
    public bool MoveChannel(ChannelViewModel channel, int offset)
    {
        ArgumentNullException.ThrowIfNull(channel);

        if (!CanReorderChannels || !channel.CanModify || offset == 0)
        {
            return false;
        }

        var index = VisibleChannels.IndexOf(channel);
        if (index < 0)
        {
            return false;
        }

        var step = Math.Sign(offset);
        var neighbourIndex = index + step;
        while (neighbourIndex >= 0 && neighbourIndex < VisibleChannels.Count)
        {
            if (VisibleChannels[neighbourIndex].CanModify)
            {
                break;
            }

            neighbourIndex += step;
        }

        if (neighbourIndex < 0 || neighbourIndex >= VisibleChannels.Count)
        {
            return false;
        }

        return ReorderChannel(
            channel.Channel.Id,
            VisibleChannels[neighbourIndex].Channel.Id,
            placeAfter: step > 0);
    }

    /// <summary>
    /// Moves a channel to a sidebar category (<c>null</c> = Uncategorized). Category moves are
    /// independent of the active sort and do not touch the personalized rank.
    /// </summary>
    public bool MoveChannelToCategory(Guid channelId, string? categoryId)
    {
        if (_channelManager is null)
        {
            return false;
        }

        var channel = _channelManager.FindChannel(channelId);
        if (channel is null || string.Equals(channel.CategoryId, categoryId, StringComparison.Ordinal))
        {
            return false;
        }

        return _channelManager.ChangeCategory(channelId, categoryId).IsSuccess;
    }

    /// <summary>
    /// Moves the whole group one step through the visible order. The moved channels keep their
    /// relative order and one shared definition places them after the neighbour they pass, so a
    /// group move can never split the selection.
    /// </summary>
    public bool MoveChannelsByOffset(IReadOnlyCollection<Guid> ids, int offset)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (!CanReorderChannels || _channelManager is null || offset == 0 || ids.Count == 0)
        {
            return false;
        }

        var set = new HashSet<Guid>(ids);
        var moved = VisibleChannels
            .Where(channel => set.Contains(channel.Channel.Id))
            .ToList();
        if (moved.Count == 0 || moved.Any(channel => !channel.CanModify))
        {
            return false;
        }

        var firstIndex = VisibleChannels.IndexOf(moved[0]);
        var restBefore = 0;
        for (var index = 0; index < firstIndex; index++)
        {
            if (!set.Contains(VisibleChannels[index].Channel.Id))
            {
                restBefore++;
            }
        }

        var visibleIds = VisibleChannels.Select(channel => channel.Channel.Id).ToList();
        var slot = restBefore + Math.Sign(offset);
        return _channelManager
            .MoveChannelsToSlot(moved.Select(channel => channel.Channel.Id).ToArray(), slot, visibleIds)
            .IsSuccess;
    }

    /// <summary>
    /// Moves several selected channels to a sidebar category (<c>null</c> = Uncategorized) with a
    /// single save. Samples are ignored by the manager.
    /// </summary>
    public bool MoveChannelsToCategory(IReadOnlyCollection<Guid> ids, string? categoryId)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (_channelManager is null || ids.Count == 0)
        {
            return false;
        }

        return _channelManager.ChangeCategoryMany(ids, categoryId).IsSuccess;
    }

    /// <summary>Sets the favorite flag on several selected channels with a single save.</summary>
    public bool SetChannelsFavorite(IReadOnlyCollection<Guid> ids, bool isFavorite)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (_channelManager is null || ids.Count == 0)
        {
            return false;
        }

        return _channelManager.SetFavoriteMany(ids, isFavorite).IsSuccess;
    }

    /// <summary>Deletes several selected channels in one library reset and one save.</summary>
    public Task<ChannelSaveResult> DeleteChannelsAsync(IReadOnlyCollection<Guid> ids) =>
        _channelManager is null || ids.Count == 0
            ? Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.NotFound))
            : _channelManager.DeleteManyAsync(ids);

    /// <summary>Category choices shared by the editor and the change-category dialog.</summary>
    public IReadOnlyList<ChannelCategoryOption> CreateCategoryOptions()
    {
        var options = OrderedCategories()
            .Select(category => new ChannelCategoryOption(
                category.Id,
                category.GetDisplayName(_localization.CurrentLanguage),
                category.Icon))
            .ToList();

        // Uncategorized is always the last choice in every sort mode.
        options.Add(new ChannelCategoryOption(
            null,
            _localization.Get("Nav.Uncategorized"),
            CategoryIcons.UncategorizedKey));
        return options;
    }

    /// <summary>
    /// Replaces the selection with one channel. This is the plain-click behaviour: only the
    /// clicked card is selected and it becomes the anchor for a later Shift+click.
    /// </summary>
    public void SelectOnly(ChannelViewModel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        _selectionAnchorId = channel.Channel.Id;
        ApplySelectionSet(new[] { channel.Channel.Id });
    }

    /// <summary>Toggles one channel in the set, the Ctrl+click behaviour, and moves the anchor.</summary>
    public void ToggleSelection(ChannelViewModel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        var id = channel.Channel.Id;
        if (!_selectedIds.Remove(id))
        {
            _selectedIds.Add(id);
            _selectionAnchorId = id;
        }
        else if (_selectionAnchorId == id)
        {
            _selectionAnchorId = _selectedIds.FirstOrDefault();
            if (_selectionAnchorId == Guid.Empty)
            {
                _selectionAnchorId = null;
            }
        }

        ApplySelectionSet(_selectedIds.ToList());
    }

    /// <summary>
    /// Extends the selection from the anchor to <paramref name="channel"/> in visible order.
    /// Ctrl+A and Shift+Arrow share this range definition.
    /// </summary>
    public void ExtendSelectionTo(ChannelViewModel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        var targetIndex = VisibleChannels.IndexOf(channel);
        if (targetIndex < 0)
        {
            SelectOnly(channel);
            return;
        }

        var anchorId = _selectionAnchorId ?? SelectedChannel?.Channel.Id ?? channel.Channel.Id;
        var anchorIndex = -1;
        for (var index = 0; index < VisibleChannels.Count; index++)
        {
            if (VisibleChannels[index].Channel.Id == anchorId)
            {
                anchorIndex = index;
                break;
            }
        }

        if (anchorIndex < 0)
        {
            _selectionAnchorId = channel.Channel.Id;
            ApplySelectionSet(new[] { channel.Channel.Id });
            return;
        }

        var from = Math.Min(anchorIndex, targetIndex);
        var to = Math.Max(anchorIndex, targetIndex);
        var ids = new List<Guid>(to - from + 1);
        for (var index = from; index <= to; index++)
        {
            ids.Add(VisibleChannels[index].Channel.Id);
        }

        _selectionAnchorId = anchorId;
        ApplySelectionSet(ids);
    }

    /// <summary>Selects every currently visible channel (Ctrl+A).</summary>
    public void SelectAllVisible()
    {
        var ids = VisibleChannels.Select(channel => channel.Channel.Id).ToList();
        _selectionAnchorId = ids.Count > 0 ? ids[0] : null;
        ApplySelectionSet(ids);
    }

    /// <summary>Clears the whole selection (Escape after a drag has been cancelled).</summary>
    public void ClearSelection()
    {
        _selectionAnchorId = null;
        ApplySelectionSet(Array.Empty<Guid>());
    }

    /// <summary>
    /// Resolves the payload of a drag started on <paramref name="channel"/>. A selected card drags
    /// the whole selection; dragging an unselected card first makes it the only selection.
    /// </summary>
    public IReadOnlyList<Guid> BeginChannelDrag(ChannelViewModel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        if (!_selectedIds.Contains(channel.Channel.Id) || _selectedIds.Count == 0)
        {
            SelectOnly(channel);
        }

        _selectionAnchorId ??= channel.Channel.Id;
        return SelectedChannels
            .Where(item => item.CanModify)
            .Select(item => item.Channel.Id)
            .ToArray();
    }

    private void ApplySelectionSet(IReadOnlyCollection<Guid> ids)
    {
        var set = new HashSet<Guid>(ids);
        _updatingSelection = true;
        try
        {
            _selectedIds.Clear();
            _selectedIds.UnionWith(set);

            var multi = _selectedIds.Count > 1;
            foreach (var item in _allChannels)
            {
                item.IsSelected = _selectedIds.Contains(item.Channel.Id);
                item.IsInMultiSelection = multi && item.IsSelected;
            }

            ChannelViewModel? selected = null;
            var currentId = SelectedChannel?.Channel.Id;
            if (currentId is not null && _selectedIds.Contains(currentId.Value))
            {
                selected = _allChannels.FirstOrDefault(item => item.Channel.Id == currentId.Value);
            }

            selected ??= VisibleChannels.FirstOrDefault(item => _selectedIds.Contains(item.Channel.Id));
            selected ??= _allChannels.FirstOrDefault(item => _selectedIds.Contains(item.Channel.Id));

            if (!ReferenceEquals(SelectedChannel, selected))
            {
                SelectedChannel = selected;
            }
        }
        finally
        {
            _updatingSelection = false;
        }

        RaiseSelectionChanged();
    }

    private void RaiseSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasMultipleSelection));
        OnPropertyChanged(nameof(SelectionSummary));
        OnPropertyChanged(nameof(SelectedChannels));
        UpdateChannelMoveState();
    }

    /// <summary>Clears the selection from the "N selected" indicator's action.</summary>
    [RelayCommand]
    private void ClearSelectionAction() => ClearSelection();

    partial void OnSelectedChannelChanged(ChannelViewModel? oldValue, ChannelViewModel? newValue)
    {
        // Direct assignments keep the historical single-select behaviour used by dialogs and
        // callers that only know about one channel. Selection helpers go through ApplySelectionSet
        // with the guard set, which handles the visuals and the set together.
        if (_updatingSelection)
        {
            return;
        }

        _selectionAnchorId = newValue?.Channel.Id;
        ApplySelectionSet(newValue is null ? Array.Empty<Guid>() : new[] { newValue.Channel.Id });
    }

    partial void OnViewModeChanged(LibraryViewMode value)
    {
        RaiseViewVisibility();
        if (!_syncingSettings)
        {
            _settings.Update(current => current with { DefaultView = value });
        }
    }

    partial void OnIsEmptyChanged(bool value) => RaiseViewVisibility();

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasSearchText));
        OnPropertyChanged(nameof(IsSearching));
        RefreshVisibleChannels();
    }

    partial void OnCategorySearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasCategorySearchText));
        OnPropertyChanged(nameof(IsCategorySearching));
        ApplyCategoryFilter();
    }

    partial void OnSortOptionChanged(ChannelSortOption value)
    {
        RaiseSortSelection();
        OnPropertyChanged(nameof(SortLabel));
        if (!_syncingSettings)
        {
            _settings.Update(current => current with { SortOption = value });
        }

        RefreshVisibleChannels();
    }

    partial void OnCategorySortChanged(CategorySortOption value)
    {
        RaiseCategorySortSelection();
        if (!_syncingSettings)
        {
            _settings.Update(current => current with { CategorySort = value });
        }

        ApplyCategorySort();
        RefreshVisibleChannels();
    }

    private void RaiseCategorySortSelection()
    {
        OnPropertyChanged(nameof(IsCategorySortPersonalized));
        OnPropertyChanged(nameof(IsCategorySortNameAscending));
        OnPropertyChanged(nameof(IsCategorySortNameDescending));
        OnPropertyChanged(nameof(CategorySortTooltip));
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        // An import (or any code path) may change the persisted preferences while this view model
        // lives. Restore the observable properties without re-saving them.
        var current = _settings.Current;

        _syncingSettings = true;
        try
        {
            if (ViewMode != current.DefaultView)
            {
                ViewMode = current.DefaultView;
            }

            if (SortOption != current.SortOption && IsCategorySortAvailable)
            {
                SortOption = current.SortOption;
            }

            if (CategorySort != current.CategorySort)
            {
                CategorySort = current.CategorySort;
            }
        }
        finally
        {
            _syncingSettings = false;
        }
    }

    /// <summary>Categories in the active display order (Uncategorized is appended separately).</summary>
    public IReadOnlyList<Category> OrderedCategories() =>
        CategoryOrdering.Order(_catalog.Categories, CategorySort, _localization.CurrentLanguage);

    /// <summary>
    /// Reorders the existing sidebar entries in place so selection, counts and handlers survive a
    /// sort or language change. The catalog's manual order is never touched.
    /// </summary>
    private void ApplyCategorySort()
    {
        var byId = Categories
            .Where(item => item.CategoryId is not null)
            .ToDictionary(item => item.CategoryId!, StringComparer.Ordinal);

        var desired = new List<NavigationItemViewModel>(Categories.Count);
        foreach (var category in OrderedCategories())
        {
            if (byId.TryGetValue(category.Id, out var item))
            {
                desired.Add(item);
            }
        }

        var uncategorized = Categories.FirstOrDefault(item => item.IsUncategorized);
        if (uncategorized is not null)
        {
            desired.Add(uncategorized);
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var currentIndex = Categories.IndexOf(desired[index]);
            if (currentIndex != index && currentIndex >= 0)
            {
                Categories.Move(currentIndex, index);
            }
        }

        UpdateCategoryReorderState();
    }

    private void UpdateCategoryReorderState()
    {
        var canReorder = CategorySort == CategorySortOption.Personalized && !IsCategorySearching;
        var tooltip = IsCategorySearching
            ? _localization.Get("Tooltip.ReorderCategorySearchActive")
            : canReorder
                ? null
                : _localization.Get("Tooltip.ReorderCategoryDisabled");

        foreach (var item in Categories)
        {
            item.CanReorder = canReorder && !item.IsUncategorized;
            item.ReorderTooltip = item.IsUncategorized ? null : tooltip;
        }
    }

    private void SelectSort(ChannelSortOption option)
    {
        // The category order only makes sense where several categories are visible at once.
        if (option == ChannelSortOption.Category && !IsCategorySortAvailable)
        {
            return;
        }

        SortOption = option;
    }

    private void RaiseSortSelection()
    {
        OnPropertyChanged(nameof(IsSortPersonalized));
        OnPropertyChanged(nameof(IsSortNameAscending));
        OnPropertyChanged(nameof(IsSortNameDescending));
        OnPropertyChanged(nameof(IsSortHandleAscending));
        OnPropertyChanged(nameof(IsSortHandleDescending));
        OnPropertyChanged(nameof(IsSortDateAddedNewest));
        OnPropertyChanged(nameof(IsSortDateAddedOldest));
        OnPropertyChanged(nameof(IsSortCategory));
        OnPropertyChanged(nameof(CanReorderChannels));
    }

    private static string SortKey(ChannelSortOption option) => "Sort." + option;

    private void SelectNavigation(NavigationItemViewModel item)
    {
        if (ReferenceEquals(item, _selectedNavigation))
        {
            return;
        }

        _selectedNavigation.IsSelected = false;
        _selectedNavigation = item;
        item.IsSelected = true;

        OnPropertyChanged(nameof(SelectedNavigation));
        OnNavigationContextChanged();
    }

    /// <summary>
    /// Re-evaluates the navigation-dependent sort availability. Leaving All/Favorites while the
    /// category sort is active falls back to the personalized order, because a single-category
    /// view has nothing to group.
    /// </summary>
    private void OnNavigationContextChanged()
    {
        OnPropertyChanged(nameof(IsCategorySortAvailable));

        if (SortOption == ChannelSortOption.Category && !IsCategorySortAvailable)
        {
            SortOption = ChannelSortOption.Personalized;
            return;
        }

        RefreshVisibleChannels();
    }

    private void RequestEditCategory(NavigationItemViewModel item)
    {
        if (item.CanEdit && item.CategoryId is not null)
        {
            EditCategoryRequested?.Invoke(this, new CategoryRequestedEventArgs(item.CategoryId));
        }
    }

    private void RequestDeleteCategory(NavigationItemViewModel item)
    {
        if (item.CanDelete && item.CategoryId is not null)
        {
            DeleteCategoryRequested?.Invoke(this, new CategoryRequestedEventArgs(item.CategoryId));
        }
    }

    void IChannelInteraction.Open(ChannelViewModel channel) =>
        OpenChannelRequested?.Invoke(this, new ChannelRequestedEventArgs(channel.Channel.Id));

    void IChannelInteraction.CopyUrl(ChannelViewModel channel) =>
        CopyChannelUrlRequested?.Invoke(this, new ChannelRequestedEventArgs(channel.Channel.Id));

    void IChannelInteraction.Edit(ChannelViewModel channel) =>
        EditChannelRequested?.Invoke(this, new ChannelRequestedEventArgs(channel.Channel.Id));

    void IChannelInteraction.ChangeCategory(ChannelViewModel channel) =>
        ChangeChannelCategoryRequested?.Invoke(this, new ChannelRequestedEventArgs(channel.Channel.Id));

    void IChannelInteraction.ToggleFavorite(ChannelViewModel channel)
    {
        if (HasMultipleSelection && IsSelected(channel.Channel.Id))
        {
            SetChannelsFavorite(_selectedIds.ToList(), !channel.IsFavorite);
            return;
        }

        _channelManager?.ToggleFavorite(channel.Channel.Id);
    }

    void IChannelInteraction.Delete(ChannelViewModel channel) =>
        DeleteChannelRequested?.Invoke(this, new ChannelRequestedEventArgs(channel.Channel.Id));

    void IChannelInteraction.RefreshMetadata(ChannelViewModel channel) =>
        FireAndForget.Run(
            () => RefreshMetadataAsync(channel),
            "ui-refresh",
            _ => ShowNotification("Storage.Notice.UnexpectedError", NotificationSeverity.Error));

    void IChannelInteraction.MoveUp(ChannelViewModel channel)
    {
        if (HasMultipleSelection && IsSelected(channel.Channel.Id))
        {
            MoveChannelsByOffset(_selectedIds.ToList(), -1);
            return;
        }

        MoveChannel(channel, -1);
    }

    void IChannelInteraction.MoveDown(ChannelViewModel channel)
    {
        if (HasMultipleSelection && IsSelected(channel.Channel.Id))
        {
            MoveChannelsByOffset(_selectedIds.ToList(), 1);
            return;
        }

        MoveChannel(channel, 1);
    }

    /// <summary>
    /// Refreshes API metadata for one channel. The first call only resolves and diffs the values;
    /// existing non-empty values are replaced only after the user confirms. Nothing is written,
    /// downloaded or announced when the confirmation is cancelled.
    /// </summary>
    internal async Task RefreshMetadataAsync(ChannelViewModel item)
    {
        if (_channelManager is null || item.IsRefreshing)
        {
            return;
        }

        item.IsRefreshing = true;
        try
        {
            var prepared = await _channelManager
                .PrepareRefreshAsync(item.Channel.Id)
                .ConfigureAwait(true);

            if (!prepared.IsSuccess || prepared.Preview is null)
            {
                ShowRefreshError(prepared.Error, prepared.YouTubeFailure);
                return;
            }

            var preview = prepared.Preview;
            if (preview.HasChanges)
            {
                var confirm = ConfirmRefreshOverwrite;
                if (confirm is null || !await confirm(preview).ConfigureAwait(true))
                {
                    return;
                }
            }

            var result = await _channelManager
                .ApplyRefreshAsync(preview)
                .ConfigureAwait(true);

            if (result.IsSuccess)
            {
                ShowNotification(
                    result.IsPartial
                        ? "Channel.Refresh.Partial"
                        : "Channel.Refresh.Success",
                    result.IsPartial ? NotificationSeverity.Warning : NotificationSeverity.Success);
                return;
            }

            ShowRefreshError(result.Error, result.YouTubeFailure);
        }
        finally
        {
            item.IsRefreshing = false;
        }
    }

    private void ShowRefreshError(ChannelValidationError error, YouTubeApiFailure? failure)
    {
        var key = error switch
        {
            ChannelValidationError.MetadataFailed => YouTubeFailureText.Key(
                failure ?? YouTubeApiFailure.UnexpectedResponse),
            ChannelValidationError.SampleLocked => "Channel.Error.SampleLocked",
            ChannelValidationError.NotFound => "Channel.Error.NotFound",
            _ => "Channel.Error.SaveFailed",
        };

        ShowNotification(key, NotificationSeverity.Error);
    }

    private void ShowNotification(string key, NotificationSeverity severity)
    {
        CancelNotificationExpiry();

        _notificationKey = key;
        NotificationMessage = _localization.Get(key);
        NotificationLevel = severity;
        HasNotification = true;

        // Success is transient feedback; warnings and errors stay until the user dismisses them.
        if (severity != NotificationSeverity.Success)
        {
            return;
        }

        var expiry = new CancellationTokenSource();
        _notificationExpiry = expiry;
        PendingNotificationExpiry = ExpireNotificationAsync(expiry.Token);
    }

    private async Task ExpireNotificationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _notificationScheduler
                .DelayAsync(NotificationDisplayDuration, cancellationToken)
                .ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested || _disposed)
        {
            return;
        }

        HasNotification = false;
        NotificationMessage = string.Empty;
        _notificationKey = null;
        CancelNotificationExpiry();
    }

    private void CancelNotificationExpiry()
    {
        var expiry = _notificationExpiry;
        _notificationExpiry = null;
        PendingNotificationExpiry = null;

        if (expiry is null)
        {
            return;
        }

        expiry.Cancel();
        expiry.Dispose();
    }

    private void OnPersistenceChanged(object? sender, EventArgs e) => RefreshPersistenceState();

    private void RefreshPersistenceState()
    {
        HasUnsavedChanges = _persistenceStatus?.HasUnsavedChanges == true;
    }

    /// <summary>Shows the first non-blocking load notice once the shell exists.</summary>
    private void ShowStartupNotices()
    {
        var key = _startupLoad?.NoticeKeys().FirstOrDefault();
        if (key is not null)
        {
            ShowNotification(key, NotificationSeverity.Warning);
        }
    }

    private void OnLibraryChanged(object? sender, NotifyCollectionChangedEventArgs e) => ReloadChannels();

    private void OnChannelsChanged(object? sender, EventArgs e) => ReloadChannels();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (HasNotification && _notificationKey is not null)
        {
            NotificationMessage = _localization.Get(_notificationKey);
        }

        UpdateLocalizedText();
    }

    private void OnCategoriesChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var kind = _selectedNavigation.Kind;
        var categoryId = _selectedNavigation.CategoryId;

        BuildCategories();
        RestoreSelection(kind, categoryId);
        ReloadChannels();
        UpdateLocalizedText();
    }

    private void BuildCategories()
    {
        Categories.Clear();

        foreach (var category in OrderedCategories())
        {
            var brush = CategoryVisuals.GetBrush(category.Color);

            Categories.Add(new NavigationItemViewModel(
                NavigationKind.Category,
                category.Id,
                SelectNavigation,
                category.IsBuiltIn ? null : RequestEditCategory,
                category.IsBuiltIn ? null : RequestDeleteCategory)
            {
                DisplayName = category.GetDisplayName(_localization.CurrentLanguage),
                CanEdit = !category.IsBuiltIn,
                CanDelete = !category.IsBuiltIn,
                IsBuiltIn = category.IsBuiltIn,
                CanReorder = true,
                IconKey = category.Icon,
                ColorBrush = brush,
                HasColor = brush is not null,
            });
        }

        Categories.Add(new NavigationItemViewModel(
            NavigationKind.Category,
            null,
            SelectNavigation)
        {
            DisplayName = _localization.Get("Nav.Uncategorized"),
            CanReorder = false,
            IconKey = CategoryIcons.UncategorizedKey,
        });

        ApplyCategoryFilter();
    }

    /// <summary>
    /// Rebuilds the visible category list from <see cref="Categories"/>. The source collection is
    /// never reordered or trimmed here, so a filtered-out selection and channel drops stay valid.
    /// </summary>
    private void ApplyCategoryFilter()
    {
        VisibleCategories.Clear();
        foreach (var item in Categories)
        {
            if (CategoryFilter.Matches(item.DisplayName, CategorySearchText))
            {
                VisibleCategories.Add(item);
            }
        }

        OnPropertyChanged(nameof(ShowCategorySearchEmptyState));
        UpdateCategoryReorderState();
    }

    private void RestoreSelection(NavigationKind kind, string? categoryId)
    {
        NavigationItemViewModel target = kind switch
        {
            NavigationKind.AllChannels => PrimaryNavigation[0],
            NavigationKind.Favorites => PrimaryNavigation[1],
            _ => Categories.FirstOrDefault(item =>
                     string.Equals(item.CategoryId, categoryId, StringComparison.Ordinal))
                 ?? PrimaryNavigation[0],
        };

        foreach (var item in PrimaryNavigation)
        {
            item.IsSelected = false;
        }

        foreach (var item in Categories)
        {
            item.IsSelected = false;
        }

        _selectedNavigation = target;
        target.IsSelected = true;
        OnPropertyChanged(nameof(SelectedNavigation));
        OnNavigationContextChanged();
    }

    private void ReloadChannels()
    {
        var selectedIds = _selectedIds.ToList();

        _allChannels.Clear();
        foreach (var channel in ChannelOrdering.SortPersonalized(_library))
        {
            _allChannels.Add(new ChannelViewModel(channel, this, _avatars, _localization)
            {
                CategoryName = ResolveCategoryName(channel.CategoryId),
            });
        }

        ApplySelectionSet(selectedIds);

        UpdateCounts();
        RefreshVisibleChannels();
    }

    private void RefreshVisibleChannels()
    {
        // A library change during a drag invalidates the ghost's slot. Drop the preview before
        // projecting the fresh order; the next DragOver shows a corrected ghost.
        if (_dropPlaceholder is not null)
        {
            ResetDropPreviewState();
        }

        UpdateChannelReorderState();

        IEnumerable<ChannelViewModel> filtered = _selectedNavigation.Kind switch
        {
            NavigationKind.AllChannels => _allChannels,
            NavigationKind.Favorites => _allChannels.Where(item => item.IsFavorite),
            _ => _allChannels.Where(item =>
                string.Equals(item.Channel.CategoryId, _selectedNavigation.CategoryId, StringComparison.Ordinal)),
        };

        if (IsSearching)
        {
            filtered = filtered.Where(item => ChannelSearch.Matches(item.Channel, SearchText));
        }

        var byId = _allChannels.ToDictionary(item => item.Channel.Id);
        var ordered = ChannelOrdering
            .Sort(filtered.Select(item => item.Channel), SortOption)
            .Select(channel => byId[channel.Id])
            .ToList();

        VisibleChannels.Clear();
        foreach (var item in ordered)
        {
            VisibleChannels.Add(item);
        }

        BuildGroups(ordered);
        UpdateChannelMoveState();

        var visibleIds = ordered.Select(item => item.Channel.Id).ToHashSet();
        if (_selectedIds.RemoveWhere(id => !visibleIds.Contains(id)) > 0)
        {
            if (_selectionAnchorId is { } anchor && !visibleIds.Contains(anchor))
            {
                _selectionAnchorId = null;
            }

            ApplySelectionSet(_selectedIds.ToList());
        }
        else if (SelectedChannel is not null && !VisibleChannels.Contains(SelectedChannel))
        {
            ApplySelectionSet(_selectedIds.ToList());
        }

        UpdateEmptyState();
        UpdateHeader();
    }

    /// <summary>
    /// Enables the keyboard/menu move actions only where they can actually do something: the
    /// Personalized order with a modifiable neighbour in that direction.
    /// </summary>
    private void UpdateChannelMoveState()
    {
        var groupUp = HasMultipleSelection && CanMoveSelection(-1);
        var groupDown = HasMultipleSelection && CanMoveSelection(1);

        for (var index = 0; index < VisibleChannels.Count; index++)
        {
            var channel = VisibleChannels[index];
            var useGroup = HasMultipleSelection && channel.IsSelected;
            channel.CanMoveUp = CanReorderChannels && channel.CanModify &&
                                 (useGroup ? groupUp : HasModifiableNeighbour(index, -1));
            channel.CanMoveDown = CanReorderChannels && channel.CanModify &&
                                   (useGroup ? groupDown : HasModifiableNeighbour(index, 1));
        }
    }

    /// <summary>True when the whole selection can move one step in <paramref name="step"/>.</summary>
    private bool CanMoveSelection(int step)
    {
        var first = -1;
        var last = -1;
        for (var index = 0; index < VisibleChannels.Count; index++)
        {
            if (!_selectedIds.Contains(VisibleChannels[index].Channel.Id))
            {
                continue;
            }

            if (first < 0)
            {
                first = index;
            }

            last = index;
        }

        if (first < 0 || last < 0)
        {
            return false;
        }

        if (step < 0)
        {
            return VisibleChannels.Take(first).Any(channel => channel.CanModify);
        }

        return VisibleChannels.Skip(last + 1).Any(channel => channel.CanModify);
    }

    private bool HasModifiableNeighbour(int index, int step)
    {
        for (var neighbour = index + step;
             neighbour >= 0 && neighbour < VisibleChannels.Count;
             neighbour += step)
        {
            if (VisibleChannels[neighbour].CanModify)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Keeps every card's reorder affordance in sync with the active sort. The grip stays visible
    /// but dimmed outside the Personalized order, where the localized tooltip explains why.
    /// </summary>
    private void UpdateChannelReorderState()
    {
        foreach (var channel in _allChannels)
        {
            var canReorder = CanReorderChannels && channel.CanModify;
            channel.CanReorder = canReorder;
            channel.ReorderTooltip = !channel.CanModify
                ? _localization.Get("Tooltip.ReorderSample")
                : canReorder
                    ? _localization.Get("Tooltip.ReorderChannel")
                    : _localization.Get("Tooltip.ReorderDisabled");
        }
    }

    /// <summary>
    /// Builds the presentation groups. A normal sort has one unlabelled group; the category sort
    /// produces sections in sidebar order with Uncategorized last and name A–Z inside each.
    /// </summary>
    private void BuildGroups(IReadOnlyList<ChannelViewModel> ordered)
    {
        VisibleGroups.Clear();

        if (SortOption != ChannelSortOption.Category || !IsCategorySortAvailable)
        {
            VisibleGroups.Add(new ChannelGroupViewModel(string.Empty, ordered));
            RebuildRows();
            return;
        }

        var categorized = new Dictionary<string, List<ChannelViewModel>>(StringComparer.Ordinal);
        var uncategorized = new List<ChannelViewModel>();

        foreach (var item in ordered)
        {
            var categoryId = item.Channel.CategoryId;
            if (string.IsNullOrEmpty(categoryId))
            {
                uncategorized.Add(item);
                continue;
            }

            if (!categorized.TryGetValue(categoryId, out var bucket))
            {
                bucket = new List<ChannelViewModel>();
                categorized[categoryId] = bucket;
            }

            bucket.Add(item);
        }

        foreach (var category in OrderedCategories())
        {
            if (!categorized.Remove(category.Id, out var bucket))
            {
                continue;
            }

            VisibleGroups.Add(new ChannelGroupViewModel(
                category.GetDisplayName(_localization.CurrentLanguage),
                SortSection(bucket),
                category.Icon));
        }

        // A channel can reference a category that was removed from the catalog (for example a
        // hand-edited file). Keep it visible in its own section instead of dropping it.
        foreach (var (categoryId, bucket) in categorized
                     .OrderBy(pair => ResolveCategoryName(pair.Key), StringComparer.CurrentCultureIgnoreCase))
        {
            VisibleGroups.Add(new ChannelGroupViewModel(
                ResolveCategoryName(categoryId),
                SortSection(bucket),
                CategoryIcons.DefaultKey));
        }

        if (uncategorized.Count > 0)
        {
            VisibleGroups.Add(new ChannelGroupViewModel(
                _localization.Get("Nav.Uncategorized"),
                SortSection(uncategorized),
                CategoryIcons.UncategorizedKey,
                isUncategorized: true));
        }

        RebuildRows();
    }

    partial void OnGridColumnsChanged(int value)
    {
        var clamped = Math.Clamp(value, 1, 12);
        if (clamped != value)
        {
            GridColumns = clamped;
            return;
        }

        RebuildRows();
    }

    /// <summary>
    /// Flattens the presentation groups into rows. Grid rows carry several cards; list rows carry
    /// one. Both collections drive a virtualizing panel, so only visible rows are realized.
    /// </summary>
    private void RebuildRows()
    {
        GridRows.Clear();
        ListRows.Clear();

        // A preview is only legal in the Personalized order, which always has one unlabelled
        // group. The ghost is a row item, so it reserves real layout space and can never overlap a
        // card; the virtualizing panel still realizes only the rows currently in view.
        if (_dropPreviewOrder is not null && VisibleGroups.Count == 1 && !VisibleGroups[0].ShowHeader)
        {
            AddRows(_dropPreviewOrder, headerTitle: null, headerIcon: null);
            return;
        }

        foreach (var group in VisibleGroups)
        {
            AddRows(group.Channels, group.ShowHeader ? group.Title : null, group.IconKey);
        }
    }

    private void AddRows(
        IReadOnlyList<ChannelViewModel> channels,
        string? headerTitle,
        string? headerIcon)
    {
        if (headerTitle is not null)
        {
            GridRows.Add(LibraryRowViewModel.Header(headerTitle, headerIcon));
            ListRows.Add(LibraryRowViewModel.Header(headerTitle, headerIcon));
        }

        var columns = Math.Max(1, GridColumns);
        for (var index = 0; index < channels.Count; index += columns)
        {
            var count = Math.Min(columns, channels.Count - index);
            var slice = new ChannelViewModel[count];
            for (var offset = 0; offset < count; offset++)
            {
                slice[offset] = channels[index + offset];
            }

            GridRows.Add(LibraryRowViewModel.ChannelsRow(slice));
        }

        foreach (var channel in channels)
        {
            ListRows.Add(LibraryRowViewModel.ChannelsRow(new[] { channel }));
        }
    }

    private static IReadOnlyList<ChannelViewModel> SortSection(
        IReadOnlyList<ChannelViewModel> section)
    {
        var byId = section.ToDictionary(item => item.Channel.Id);
        return ChannelOrdering
            .SortByName(section.Select(item => item.Channel), descending: false)
            .Select(channel => byId[channel.Id])
            .ToList();
    }

    private void UpdateCounts()
    {
        PrimaryNavigation[0].Count = _allChannels.Count;
        PrimaryNavigation[1].Count = _allChannels.Count(item => item.IsFavorite);

        foreach (var item in Categories)
        {
            item.Count = _allChannels.Count(channel =>
                string.Equals(channel.Channel.CategoryId, item.CategoryId, StringComparison.Ordinal));
        }

        UpdateAccessibleNames();
    }

    /// <summary>
    /// Adds the live count to every navigation entry for screen readers. Counts are updated in
    /// place, so the same view-model instances keep selection, commands and handlers.
    /// </summary>
    private void UpdateAccessibleNames()
    {
        foreach (var item in PrimaryNavigation)
        {
            item.AccessibleName =
            $"{Helpers.TextDirection.Isolate(item.DisplayName)}, {FormatChannelCount(item.Count)}";
        }

        foreach (var item in Categories)
        {
            item.AccessibleName =
            $"{Helpers.TextDirection.Isolate(item.DisplayName)}, {FormatChannelCount(item.Count)}";
        }
    }

    private void UpdateEmptyState()
    {
        IsEmpty = VisibleChannels.Count == 0;

        if (!IsEmpty)
        {
            EmptyTitle = string.Empty;
            EmptyBody = string.Empty;
            return;
        }

        if (IsSearching)
        {
            EmptyTitle = _localization.Get("Empty.Search.Title");
            EmptyBody = _localization.Get("Empty.Search.Body");
            return;
        }

        var (titleKey, bodyKey) = _selectedNavigation.Kind switch
        {
            NavigationKind.AllChannels => ("Empty.Library.Title", "Empty.Library.Body"),
            NavigationKind.Favorites => ("Empty.Favorites.Title", "Empty.Favorites.Body"),
            _ => ("Empty.Category.Title", "Empty.Category.Body"),
        };

        EmptyTitle = _localization.Get(titleKey);
        EmptyBody = _localization.Get(bodyKey);
    }

    private void UpdateHeader()
    {
        HeaderTitle = _selectedNavigation.DisplayName;
        HeaderSubtitle = FormatChannelCount(VisibleChannels.Count);
    }

    private string FormatChannelCount(int count) =>
        LocalizedFormat.FormatCounted(_localization, "Count.Channels", count);

    private void UpdateLocalizedText()
    {
        PrimaryNavigation[0].DisplayName = _localization.Get("Nav.AllChannels");
        PrimaryNavigation[1].DisplayName = _localization.Get("Nav.Favorites");

        foreach (var item in Categories)
        {
            item.DisplayName = item.IsUncategorized
                ? _localization.Get("Nav.Uncategorized")
                : _catalog.FindById(item.CategoryId)?.GetDisplayName(_localization.CurrentLanguage)
                  ?? item.CategoryId
                  ?? string.Empty;
        }

        foreach (var channel in _allChannels)
        {
            channel.CategoryName = ResolveCategoryName(channel.Channel.CategoryId);
            channel.RefreshLocalizedText();
        }

        UpdateAccessibleNames();

        OnPropertyChanged(nameof(IsRightToLeft));
        OnPropertyChanged(nameof(SortLabel));
        OnPropertyChanged(nameof(CategorySortTooltip));
        OnPropertyChanged(nameof(SelectionSummary));
        ApplyCategorySort();
        ApplyCategoryFilter();
        RefreshVisibleChannels();
    }

    private string ResolveCategoryName(string? categoryId)
    {
        if (categoryId is null)
        {
            return _localization.Get("Nav.Uncategorized");
        }

        return _catalog.FindById(categoryId)?.GetDisplayName(_localization.CurrentLanguage) ?? categoryId;
    }

    private void RaiseViewVisibility()
    {
        OnPropertyChanged(nameof(IsGridView));
        OnPropertyChanged(nameof(IsListView));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ShowGrid));
        OnPropertyChanged(nameof(ShowList));
    }
}
