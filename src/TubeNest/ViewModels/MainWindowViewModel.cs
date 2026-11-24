using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Drives the application shell: sidebar navigation, the visible channel set, the
/// grid/list presentation and selection.
/// </summary>
/// <remarks>
/// Phase 2 scope: navigation filters, view switching and selection are live.
/// Search, sorting, favorites toggling and channel actions belong to later phases and are
/// disabled in the UI rather than simulated here.
/// </remarks>
public sealed partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly ILocalizationService _localization;
    private readonly ISettingsService _settings;
    private readonly List<ChannelViewModel> _allChannels = new();

    private NavigationItemViewModel _selectedNavigation;
    private bool _disposed;

    [ObservableProperty]
    private ChannelViewModel? _selectedChannel;

    [ObservableProperty]
    private LibraryViewMode _viewMode = LibraryViewMode.Grid;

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

    public MainWindowViewModel(
        ChannelLibrary library,
        CategoryCatalog catalog,
        ILocalizationService localization,
        ISettingsService settings,
        bool isDevelopmentSeed = false)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        IsDevelopmentSeed = isDevelopmentSeed;

        // Restore the stored presentation without triggering a redundant save.
        _viewMode = settings.Current.DefaultView;

        PrimaryNavigation = new[]
        {
            new NavigationItemViewModel(NavigationKind.AllChannels, null, SelectNavigation),
            new NavigationItemViewModel(NavigationKind.Favorites, null, SelectNavigation),
        };

        Categories = catalog.Categories
            .Select(category => new NavigationItemViewModel(NavigationKind.Category, category.Id, SelectNavigation))
            .Append(new NavigationItemViewModel(NavigationKind.Category, null, SelectNavigation))
            .ToArray();

        _selectedNavigation = PrimaryNavigation[0];
        _selectedNavigation.IsSelected = true;

        VisibleChannels = new ObservableCollection<ChannelViewModel>();

        _library.CollectionChanged += OnLibraryChanged;
        _localization.LanguageChanged += OnLanguageChanged;

        UpdateLocalizedText();
        ReloadChannels();
    }

    /// <summary>Raised when the user asks to open the settings dialog.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>All Channels and Favorites, in display order.</summary>
    public IReadOnlyList<NavigationItemViewModel> PrimaryNavigation { get; }

    /// <summary>The 18 built-in categories followed by the virtual Uncategorized filter.</summary>
    public IReadOnlyList<NavigationItemViewModel> Categories { get; }

    /// <summary>Channels matching the current navigation filter. Shared by the grid and the list.</summary>
    public ObservableCollection<ChannelViewModel> VisibleChannels { get; }

    /// <summary>True when the app is running with development sample data (Debug builds only).</summary>
    public bool IsDevelopmentSeed { get; }

    public NavigationItemViewModel SelectedNavigation => _selectedNavigation;

    public bool IsGridView => ViewMode == LibraryViewMode.Grid;

    public bool IsListView => ViewMode == LibraryViewMode.List;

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
        _library.CollectionChanged -= OnLibraryChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    [RelayCommand]
    private void SetGridView() => ViewMode = LibraryViewMode.Grid;

    [RelayCommand]
    private void SetListView() => ViewMode = LibraryViewMode.List;

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    partial void OnSelectedChannelChanged(ChannelViewModel? oldValue, ChannelViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }

    partial void OnViewModeChanged(LibraryViewMode value)
    {
        RaiseViewVisibility();
        _settings.Update(current => current with { DefaultView = value });
    }

    partial void OnIsEmptyChanged(bool value) => RaiseViewVisibility();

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
        RefreshVisibleChannels();
    }

    private void OnLibraryChanged(object? sender, NotifyCollectionChangedEventArgs e) => ReloadChannels();

    private void OnLanguageChanged(object? sender, EventArgs e) => UpdateLocalizedText();

    private void ReloadChannels()
    {
        var selectedChannelId = SelectedChannel?.Channel.Id;

        _allChannels.Clear();
        foreach (var channel in _library
                     .OrderBy(channel => channel.SortOrder)
                     .ThenBy(channel => channel.DisplayName, StringComparer.CurrentCultureIgnoreCase))
        {
            _allChannels.Add(new ChannelViewModel(channel)
            {
                CategoryName = ResolveCategoryName(channel.CategoryId),
            });
        }

        SelectedChannel = selectedChannelId is null
            ? null
            : _allChannels.FirstOrDefault(item => item.Channel.Id == selectedChannelId);

        UpdateCounts();
        RefreshVisibleChannels();
    }

    private void RefreshVisibleChannels()
    {
        var filtered = _selectedNavigation.Kind switch
        {
            NavigationKind.AllChannels => _allChannels.AsEnumerable(),
            NavigationKind.Favorites => _allChannels.Where(item => item.IsFavorite),
            _ => _allChannels.Where(item =>
                string.Equals(item.Channel.CategoryId, _selectedNavigation.CategoryId, StringComparison.Ordinal)),
        };

        VisibleChannels.Clear();
        foreach (var item in filtered)
        {
            VisibleChannels.Add(item);
        }

        if (SelectedChannel is not null && !VisibleChannels.Contains(SelectedChannel))
        {
            SelectedChannel = null;
        }

        UpdateEmptyState();
        UpdateHeader();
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

    private string FormatChannelCount(int count)
    {
        var key = count == 1 ? "Count.Channels.One" : "Count.Channels.Other";
        return string.Format(CultureInfo.CurrentCulture, _localization.Get(key), count);
    }

    private void UpdateLocalizedText()
    {
        PrimaryNavigation[0].DisplayName = _localization.Get("Nav.AllChannels");
        PrimaryNavigation[1].DisplayName = _localization.Get("Nav.Favorites");

        foreach (var item in Categories)
        {
            item.DisplayName = item.CategoryId is null
                ? _localization.Get("Nav.Uncategorized")
                : _catalog.FindById(item.CategoryId)?.GetDisplayName(_localization.CurrentLanguage)
                  ?? item.CategoryId;
        }

        foreach (var channel in _allChannels)
        {
            channel.CategoryName = ResolveCategoryName(channel.Channel.CategoryId);
        }

        UpdateHeader();
        UpdateEmptyState();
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
