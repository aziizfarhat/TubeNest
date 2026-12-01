using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Views;

public partial class MainWindow : Window
{
    /// <summary>Private drag format carrying the stable category ID.</summary>
    private static readonly DataFormat<string> CategoryIdFormat =
        DataFormat.CreateStringApplicationFormat("tubenest.category-id");

    /// <summary>Pointer travel before a press turns into a drag, to avoid accidental moves.</summary>
    private const double DragThreshold = 6;

    private readonly SettingsViewModel? _settings;
    private readonly CategoryManager? _categoryManager;
    private readonly ILocalizationService? _localization;
    private readonly ChannelManager? _channelManager;
    private readonly IAvatarImageProvider? _avatars;
    private readonly IYouTubeService? _youtube;

    private bool _isSettingsOpen;
    private bool _isCategoryDialogOpen;
    private bool _isChannelDialogOpen;

    private NavigationItemViewModel? _pressedCategory;
    private PointerPressedEventArgs? _pressedEvent;
    private Point _pressedPosition;

    private string? _draggedCategoryId;
    private NavigationItemViewModel? _dropTarget;

    public MainWindow()
    {
        InitializeComponent();

        // Tunnelling lets a press that the navigation Button consumes still start a drag.
        AddHandler(PointerPressedEvent, OnCategoryPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnCategoryPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnCategoryPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public MainWindow(MainWindowViewModel viewModel, SettingsViewModel settings)
        : this(viewModel, settings, null, null, null, null)
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        SettingsViewModel settings,
        CategoryManager? categoryManager,
        ILocalizationService? localization)
        : this(viewModel, settings, categoryManager, localization, null, null)
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        SettingsViewModel settings,
        CategoryManager? categoryManager,
        ILocalizationService? localization,
        ChannelManager? channelManager,
        IAvatarImageProvider? avatars,
        IYouTubeService? youtube = null)
        : this()
    {
        _settings = settings;
        _categoryManager = categoryManager;
        _localization = localization;
        _channelManager = channelManager;
        _avatars = avatars;
        _youtube = youtube;
        DataContext = viewModel;

        viewModel.SettingsRequested += OnSettingsRequested;
        viewModel.AddCategoryRequested += OnAddCategoryRequested;
        viewModel.EditCategoryRequested += OnEditCategoryRequested;
        viewModel.DeleteCategoryRequested += OnDeleteCategoryRequested;
        viewModel.AddChannelRequested += OnAddChannelRequested;
        viewModel.OpenChannelRequested += OnOpenChannelRequested;
        viewModel.CopyChannelUrlRequested += OnCopyChannelUrlRequested;
        viewModel.EditChannelRequested += OnEditChannelRequested;
        viewModel.ChangeChannelCategoryRequested += OnChangeChannelCategoryRequested;
        viewModel.DeleteChannelRequested += OnDeleteChannelRequested;
        viewModel.ConfirmRefreshOverwrite = ConfirmRefreshOverwriteAsync;
        Closed += OnWindowClosed;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.SettingsRequested -= OnSettingsRequested;
        viewModel.AddCategoryRequested -= OnAddCategoryRequested;
        viewModel.EditCategoryRequested -= OnEditCategoryRequested;
        viewModel.DeleteCategoryRequested -= OnDeleteCategoryRequested;
        viewModel.AddChannelRequested -= OnAddChannelRequested;
        viewModel.OpenChannelRequested -= OnOpenChannelRequested;
        viewModel.CopyChannelUrlRequested -= OnCopyChannelUrlRequested;
        viewModel.EditChannelRequested -= OnEditChannelRequested;
        viewModel.ChangeChannelCategoryRequested -= OnChangeChannelCategoryRequested;
        viewModel.DeleteChannelRequested -= OnDeleteChannelRequested;
        viewModel.ConfirmRefreshOverwrite = null;
    }

    private async void OnSettingsRequested(object? sender, EventArgs e)
    {
        if (_settings is null || _isSettingsOpen)
        {
            return;
        }

        _isSettingsOpen = true;
        try
        {
            await new SettingsDialog(_settings).ShowDialog(this);
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    private async void OnAddCategoryRequested(object? sender, EventArgs e)
    {
        if (_categoryManager is null || _localization is null || _isCategoryDialogOpen)
        {
            return;
        }

        var viewModel = new CategoryEditorViewModel(
            _localization,
            existing: null,
            draft => _categoryManager.Create(draft));

        await ShowCategoryDialogAsync(new CategoryEditorDialog(viewModel));
    }

    private async void OnEditCategoryRequested(object? sender, CategoryRequestedEventArgs e)
    {
        if (_categoryManager is null || _localization is null || _isCategoryDialogOpen)
        {
            return;
        }

        var category = _categoryManager.FindCategory(e.CategoryId);
        if (category is null || category.IsBuiltIn)
        {
            return;
        }

        var viewModel = new CategoryEditorViewModel(
            _localization,
            category,
            draft => _categoryManager.Update(category.Id, draft));

        await ShowCategoryDialogAsync(new CategoryEditorDialog(viewModel));
    }

    private async void OnDeleteCategoryRequested(object? sender, CategoryRequestedEventArgs e)
    {
        if (_categoryManager is null || _localization is null || _isCategoryDialogOpen)
        {
            return;
        }

        var category = _categoryManager.FindCategory(e.CategoryId);
        if (category is null || category.IsBuiltIn)
        {
            return;
        }

        var viewModel = new CategoryDeleteViewModel(
            _localization,
            category,
            _categoryManager.CountChannels(category.Id),
            _categoryManager.Categories,
            targetId => _categoryManager.Delete(category.Id, targetId));

        await ShowCategoryDialogAsync(new CategoryDeleteDialog(viewModel));
    }

    private async Task ShowCategoryDialogAsync(Window dialog)
    {
        _isCategoryDialogOpen = true;
        try
        {
            await dialog.ShowDialog(this);
        }
        finally
        {
            _isCategoryDialogOpen = false;
        }
    }

    private async void OnAddChannelRequested(object? sender, EventArgs e)
    {
        if (_channelManager is null ||
            _localization is null ||
            _isChannelDialogOpen)
        {
            return;
        }

        var viewModel = new ChannelEditorViewModel(
            _localization,
            _channelManager.Categories,
            existing: null,
            (draft, metadata) => _channelManager.CreateAsync(draft, metadata),
            _avatars,
            _youtube);

        await ShowChannelDialogAsync(new ChannelEditorDialog(viewModel));
    }

    private async void OnEditChannelRequested(object? sender, ChannelRequestedEventArgs e)
    {
        if (_channelManager is null ||
            _localization is null ||
            _isChannelDialogOpen ||
            DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var channel = shell.FindChannel(e.ChannelId);
        if (channel is null || channel.IsSample)
        {
            return;
        }

        var viewModel = new ChannelEditorViewModel(
            _localization,
            _channelManager.Categories,
            channel,
            (draft, _) => _channelManager.UpdateAsync(channel.Id, draft),
            _avatars,
            _youtube);

        await ShowChannelDialogAsync(new ChannelEditorDialog(viewModel));
    }

    private async void OnDeleteChannelRequested(object? sender, ChannelRequestedEventArgs e)
    {
        if (_channelManager is null ||
            _localization is null ||
            _isChannelDialogOpen ||
            DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var channel = shell.FindChannel(e.ChannelId);
        if (channel is null || channel.IsSample)
        {
            return;
        }

        var viewModel = new ChannelDeleteViewModel(
            _localization,
            channel,
            () => _channelManager.DeleteAsync(channel.Id));

        await ShowChannelDialogAsync(new ChannelDeleteDialog(viewModel));
    }

    private async void OnChangeChannelCategoryRequested(object? sender, ChannelRequestedEventArgs e)
    {
        if (_channelManager is null ||
            _localization is null ||
            _isChannelDialogOpen ||
            DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var channel = shell.FindChannel(e.ChannelId);
        if (channel is null || channel.IsSample)
        {
            return;
        }

        var viewModel = new ChannelCategoryViewModel(
            _localization,
            shell.CreateCategoryOptions(),
            channel.CategoryId,
            channel.DisplayName,
            categoryId => Task.FromResult(_channelManager.ChangeCategory(channel.Id, categoryId)));

        await ShowChannelDialogAsync(new ChannelCategoryDialog(viewModel));
    }

    private async void OnOpenChannelRequested(object? sender, ChannelRequestedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var channel = shell.FindChannel(e.ChannelId);
        if (channel is null || !YouTubeUrlParser.TryCreateLaunchUri(channel.Url, out var uri) || uri is null)
        {
            return;
        }

        await LaunchChannelUriAsync(uri);
    }

    /// <summary>Launches a channel URL; overridable so tests never open a real browser.</summary>
    protected virtual async Task LaunchChannelUriAsync(Uri uri)
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher is not null)
            {
                await launcher.LaunchUriAsync(uri);
                return;
            }

            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException)
        {
            // A missing browser must never crash the shell.
        }
    }

    private async void OnCopyChannelUrlRequested(object? sender, ChannelRequestedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var channel = shell.FindChannel(e.ChannelId);
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (channel is null || clipboard is null)
        {
            return;
        }

        try
        {
            await clipboard.SetValueAsync(DataFormat.Text, channel.Url);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or InvalidOperationException or NotSupportedException)
        {
            // Clipboard access can be denied by the platform; the URL stays visible in the editor.
        }
    }

    private async Task ShowChannelDialogAsync(Window dialog)
    {
        _isChannelDialogOpen = true;
        try
        {
            await dialog.ShowDialog(this);
        }
        finally
        {
            _isChannelDialogOpen = false;
        }
    }

    /// <summary>
    /// Shows a channel dialog that reports a value when it closes. Closing through the window
    /// chrome returns the fallback, so an accidental close never confirms anything.
    /// </summary>
    private async Task<T> ShowChannelDialogAsync<T>(Window dialog, T fallback)
    {
        _isChannelDialogOpen = true;
        try
        {
            var result = await dialog.ShowDialog<object?>(this);
            return result is T value ? value : fallback;
        }
        finally
        {
            _isChannelDialogOpen = false;
        }
    }

    private async Task<bool> ConfirmRefreshOverwriteAsync(ChannelRefreshPreview preview)
    {
        if (_localization is null || _isChannelDialogOpen)
        {
            return false;
        }

        var viewModel = new ChannelRefreshViewModel(_localization, preview);
        return await ShowChannelDialogAsync(new ChannelRefreshDialog(viewModel), fallback: false);
    }

    /// <summary>
    /// Single click selects a channel. Clicks on the open or menu buttons never change the
    /// selection, and a double click opens the channel in the default browser.
    /// </summary>
    private void OnChannelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsInsideButton(e.Source))
        {
            return;
        }

        if (DataContext is MainWindowViewModel viewModel &&
            sender is Control { DataContext: ChannelViewModel channel })
        {
            viewModel.SelectedChannel = channel;
        }
    }

    private void OnChannelDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (IsInsideButton(e.Source))
        {
            return;
        }

        if (sender is Control { DataContext: ChannelViewModel channel } &&
            channel.OpenCommand.CanExecute(null))
        {
            channel.OpenCommand.Execute(null);
        }

        e.Handled = true;
    }

    private static bool IsInsideButton(object? source)
    {
        var current = source as Visual;
        while (current is not null)
        {
            if (current is Button)
            {
                return true;
            }

            current = current.GetVisualParent();
        }

        return false;
    }

    private void OnCategoryPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _pressedCategory = null;
        _pressedEvent = null;

        if ((e.Source as Control)?.DataContext is not NavigationItemViewModel item ||
            !item.CanReorder ||
            item.CategoryId is null)
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressedCategory = item;
        _pressedEvent = e;
        _pressedPosition = e.GetPosition(this);
    }

    private async void OnCategoryPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedCategory is null || _pressedEvent is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ClearPendingDrag();
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _pressedPosition.X) < DragThreshold &&
            Math.Abs(position.Y - _pressedPosition.Y) < DragThreshold)
        {
            return;
        }

        var categoryId = _pressedCategory.CategoryId;
        var pressedEvent = _pressedEvent;
        ClearPendingDrag();

        if (categoryId is null)
        {
            return;
        }

        _draggedCategoryId = categoryId;
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(CategoryIdFormat, categoryId));

        try
        {
            await DragDrop.DoDragDropAsync(pressedEvent, data, DragDropEffects.Move);
        }
        finally
        {
            _draggedCategoryId = null;
            ClearDropIndicators();
        }
    }

    private void OnCategoryPointerReleased(object? sender, PointerReleasedEventArgs e) => ClearPendingDrag();

    private void OnCategoryDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Control control ||
            control.DataContext is not NavigationItemViewModel target ||
            _draggedCategoryId is null ||
            !target.CanReorder ||
            target.CategoryId is null ||
            string.Equals(target.CategoryId, _draggedCategoryId, StringComparison.Ordinal))
        {
            ClearDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var before = e.GetPosition(control).Y < control.Bounds.Height / 2;
        ShowDropIndicator(target, before);
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void OnCategoryDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Control { DataContext: NavigationItemViewModel target } &&
            ReferenceEquals(target, _dropTarget))
        {
            ClearDropIndicators();
        }
    }

    private void OnCategoryDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Control control ||
            control.DataContext is not NavigationItemViewModel target ||
            _draggedCategoryId is null ||
            _categoryManager is null ||
            !target.CanReorder ||
            target.CategoryId is null)
        {
            ClearDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var sourceId = _draggedCategoryId;
        var before = e.GetPosition(control).Y < control.Bounds.Height / 2;
        ClearDropIndicators();

        MoveCategory(sourceId, target.CategoryId, before);
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
    }

    /// <summary>
    /// Translates "dropped before/after this entry" into the index expected by
    /// <see cref="CategoryManager.Move(string, int)"/>, accounting for the source entry being
    /// removed first. The virtual Uncategorized entry is never part of the catalog order.
    /// </summary>
    private void MoveCategory(string sourceId, string targetId, bool before)
    {
        if (_categoryManager is null ||
            DataContext is not MainWindowViewModel viewModel ||
            string.Equals(sourceId, targetId, StringComparison.Ordinal))
        {
            return;
        }

        var categories = viewModel.Categories;
        var sourceIndex = IndexOfCategory(categories, sourceId);
        var targetIndex = IndexOfCategory(categories, targetId);
        if (sourceIndex < 0 || targetIndex < 0)
        {
            return;
        }

        var insertIndex = before ? targetIndex : targetIndex + 1;
        if (sourceIndex < insertIndex)
        {
            insertIndex--;
        }

        // The last entry is the virtual Uncategorized filter, so the last catalog index is
        // one before it.
        insertIndex = Math.Clamp(insertIndex, 0, categories.Count - 2);
        _categoryManager.Move(sourceId, insertIndex);
    }

    private static int IndexOfCategory(
        IReadOnlyList<NavigationItemViewModel> categories,
        string categoryId)
    {
        for (var index = 0; index < categories.Count; index++)
        {
            if (string.Equals(categories[index].CategoryId, categoryId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private void ShowDropIndicator(NavigationItemViewModel target, bool before)
    {
        if (!ReferenceEquals(target, _dropTarget))
        {
            ClearDropIndicators();
            _dropTarget = target;
        }

        target.ShowDropBefore = before;
        target.ShowDropAfter = !before;
    }

    private void ClearDropIndicators()
    {
        if (_dropTarget is not null)
        {
            _dropTarget.ShowDropBefore = false;
            _dropTarget.ShowDropAfter = false;
            _dropTarget = null;
        }
    }

    private void ClearPendingDrag()
    {
        _pressedCategory = null;
        _pressedEvent = null;
    }
}
