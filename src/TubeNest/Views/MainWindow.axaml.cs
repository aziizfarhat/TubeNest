using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Helpers;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Platform;
using TubeNest.ViewModels;

namespace TubeNest.Views;

public partial class MainWindow : Window
{
    /// <summary>Private drag format carrying the stable category ID.</summary>
    private static readonly DataFormat<string> CategoryIdFormat =
        DataFormat.CreateStringApplicationFormat("tubenest.category-id");

    /// <summary>Pointer travel before a press turns into a drag, to avoid accidental moves.</summary>
    private const double DragThreshold = 6;

    /// <summary>Distance from the viewport edge where a channel drag starts auto-scrolling.</summary>
    private const double DropAutoScrollEdge = 56;

    /// <summary>Pixels per 16 ms tick at the very edge of the viewport.</summary>
    private const double DropAutoScrollMaxSpeed = 28;

    /// <summary>Duration of the neighbour slide when the ghost changes slot.</summary>
    private static readonly TimeSpan ShiftAnimationDuration = TimeSpan.FromMilliseconds(150);

    /// <summary>Larger jumps snap instead of sweeping a card across the whole viewport.</summary>
    private const double ShiftAnimationMaxDistance = 500;

    /// <summary>
    /// Below this width the toolbar shows icon-only actions, so the search field keeps its
    /// minimum width instead of overlapping them.
    /// </summary>
    private const double CompactToolbarWidth = 1100;

    private readonly SettingsViewModel? _settings;
    private readonly AboutViewModel? _about;
    private readonly CategoryManager? _categoryManager;
    private readonly ILocalizationService? _localization;
    private readonly ChannelManager? _channelManager;
    private readonly IAvatarImageProvider? _avatars;
    private readonly IYouTubeService? _youtube;
    private readonly LibraryTransferService? _libraryTransfer;

    private bool _isSettingsOpen;
    private bool _isAboutOpen;
    private bool _isCategoryDialogOpen;
    private bool _isChannelDialogOpen;

    private NavigationItemViewModel? _pressedCategory;
    private PointerPressedEventArgs? _pressedEvent;
    private Point _pressedPosition;

    private ChannelViewModel? _pressedChannel;
    private PointerPressedEventArgs? _pressedChannelEvent;
    private Point _pressedChannelPosition;

    /// <summary>
    /// A plain press on an already-selected card keeps the group intact until the gesture is known.
    /// A release without drag collapses to this channel; crossing the drag threshold clears it and
    /// drags the whole selection. Cancellation and capture loss clear it without changing selection.
    /// </summary>
    private ChannelViewModel? _pendingSelectionCollapse;

    private string? _draggedCategoryId;
    private NavigationItemViewModel? _dropTarget;

    private IReadOnlyList<Guid> _draggedChannelIds = Array.Empty<Guid>();
    private readonly List<ChannelViewModel> _draggedChannels = new();
    private ChannelViewModel? _draggedChannel;
    private ChannelDropLayout? _dropLayout;
    private ScrollViewer? _dropScroll;
    private Point _dropPointerInScroll;
    private double _dropAutoScrollSpeed;
    private DispatcherTimer? _dropAutoScrollTimer;
    private readonly bool _reducedMotion = ReducedMotion.IsEnabled();
    private int _shiftAnimationGeneration;
    private bool _allowClose;
    private bool _closeWarningVisible;

    public MainWindow()
    {
        InitializeComponent();

        // Tunnelling lets a press that the navigation Button consumes still start a drag.
        AddHandler(PointerPressedEvent, OnCategoryPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnCategoryPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnCategoryPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);

        // Tunnelling keeps the global shortcuts working whatever control currently has focus.
        AddHandler(KeyDownEvent, OnShellKeyDown, RoutingStrategies.Tunnel);
        SizeChanged += OnWindowSizeChanged;
        Deactivated += OnWindowDeactivated;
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
        IYouTubeService? youtube = null,
        AboutViewModel? about = null,
        LibraryTransferService? libraryTransfer = null)
        : this()
    {
        _settings = settings;
        _about = about;
        _categoryManager = categoryManager;
        _localization = localization;
        _channelManager = channelManager;
        _avatars = avatars;
        _youtube = youtube;
        _libraryTransfer = libraryTransfer;
        DataContext = viewModel;

        // The shell owns the language switch, so it also drives the whole-window direction.
        var directionSource = localization ?? LocalizationHost.CurrentOrDefault;
        if (directionSource is not null)
        {
            AppDirection.Initialize(directionSource);
        }

        AppDirection.Apply(this);
        UpdateGridColumns(Bounds.Width > 0 ? Bounds.Width : Width);

        viewModel.SettingsRequested += OnSettingsRequested;
        viewModel.AboutRequested += OnAboutRequested;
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
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
    }

    private async void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose ||
            _closeWarningVisible ||
            DataContext is not MainWindowViewModel viewModel ||
            !viewModel.HasUnsavedChanges)
        {
            return;
        }

        // Keep the window open, give the user a chance to retry the write, and honor an explicit
        // "quit anyway". The flag prevents a second warning while the first is visible.
        e.Cancel = true;
        _closeWarningVisible = true;
        try
        {
            var localization = _localization ?? LocalizationHost.CurrentOrDefault;
            if (localization is null)
            {
                _allowClose = true;
                Close();
                return;
            }

            var dialog = new UnsavedChangesWindow(
                new UnsavedChangesViewModel(localization),
                async () =>
                {
                    await viewModel.RetrySavesCommand.ExecuteAsync(null);
                    return !viewModel.HasUnsavedChanges;
                });

            var quitAnyway = await dialog.ShowDialog<bool>(this);
            if (quitAnyway)
            {
                _allowClose = true;
                Close();
            }
        }
        finally
        {
            _closeWarningVisible = false;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Closing -= OnWindowClosing;
        SizeChanged -= OnWindowSizeChanged;
        Deactivated -= OnWindowDeactivated;

        if (_dropAutoScrollTimer is not null)
        {
            _dropAutoScrollTimer.Tick -= OnDropAutoScrollTick;
            _dropAutoScrollTimer.Stop();
        }

        EndChannelDragFeedback();
        ClearPendingChannelDrag();

        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.SettingsRequested -= OnSettingsRequested;
        viewModel.AboutRequested -= OnAboutRequested;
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

    /// <summary>
    /// Losing the active window mid-drag must not leave a ghost or a dimmed card behind: the OS
    /// may never deliver the Drop or DragLeave that would normally clean them up.
    /// </summary>
    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        // An interrupted pointer sequence must never leave a deferred collapse behind.
        ClearPendingChannelDrag();
        EndChannelDragFeedback();
    }

    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        Classes.Set("compact", e.NewSize.Width < CompactToolbarWidth);
        UpdateGridColumns(e.NewSize.Width);

        // A column change invalidates the fixed capture. The next DragOver rebuilds it from the
        // freshly laid-out cards; the ghost is cleared so no stale slot survives the resize.
        if (_draggedChannelIds.Count > 0)
        {
            _dropLayout = null;
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.ClearChannelDropPreview();
            }
        }
    }

    /// <summary>
    /// Chooses how many 234 px cards fit on one virtualized grid row. The sidebar and page margins
    /// are reserved, and the count is clamped so slicing always stays valid.
    /// </summary>
    private void UpdateGridColumns(double windowWidth)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        const double reservedWidth = 300;
        const double cardSlotWidth = 250;
        var available = Math.Max(cardSlotWidth, windowWidth - reservedWidth);
        viewModel.GridColumns = Math.Clamp((int)Math.Floor(available / cardSlotWidth), 1, 8);
    }

    /// <summary>
    /// Global keyboard shortcuts. They are deliberately limited to combinations that never
    /// interfere with typing, and Esc only acts when it has something to clear.
    /// </summary>
    private void OnShellKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var textInputFocused = IsTextInputFocused();
        switch (e.Key)
        {
            case Key.F when control:
                ChannelSearchBox.FocusInput();
                ChannelSearchBox.Input.SelectAll();
                e.Handled = true;
                break;
            case Key.N when control:
                viewModel.AddChannelCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.A when control && !textInputFocused:
                viewModel.SelectAllVisible();
                e.Handled = true;
                break;
            case Key.Escape when viewModel.HasCategorySearchText &&
                                 CategorySearchBox.IsKeyboardFocusWithin:
                viewModel.CategorySearchText = string.Empty;
                e.Handled = true;
                break;
            case Key.Escape when viewModel.HasSearchText:
                viewModel.ClearSearchCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape when viewModel.HasSelection:
                ClearPendingChannelDrag();
                viewModel.ClearSelection();
                e.Handled = true;
                break;
        }
    }

    private bool IsTextInputFocused() =>
        TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox;

    /// <summary>
    /// Keyboard contract of a channel card or row: Enter opens, Space selects, Ctrl+Space toggles,
    /// Delete asks for the existing confirmation, Menu or Shift+F10 opens the context menu, and the
    /// arrows move focus through the visible items. Shift+arrows extend the selection.
    /// </summary>
    private void OnChannelKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Border border ||
            border.DataContext is not ChannelViewModel channel ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (channel.OpenCommand.CanExecute(null))
                {
                    channel.OpenCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Space when e.KeyModifiers.HasFlag(KeyModifiers.Control):
                viewModel.ToggleSelection(channel);
                e.Handled = true;
                break;
            case Key.Space:
                viewModel.SelectOnly(channel);
                e.Handled = true;
                break;
            case Key.Delete:
                if (channel.DeleteCommand.CanExecute(null))
                {
                    channel.DeleteCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Apps:
            case Key.F10 when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                border.ContextFlyout?.ShowAt(border);
                e.Handled = true;
                break;
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
                var target = MoveChannelFocus(border, viewModel, e.Key);
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) &&
                    target?.DataContext is ChannelViewModel targetChannel)
                {
                    viewModel.ExtendSelectionTo(targetChannel);
                }

                e.Handled = true;
                break;
        }
    }

    private static Border? MoveChannelFocus(Border current, MainWindowViewModel viewModel, Key key)
    {
        var isList = current.Classes.Contains("channelRow");
        var className = isList ? "channelRow" : "channelCard";
        var root = TopLevel.GetTopLevel(current);
        var items = root is null
            ? new List<Border>()
            : root.GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.IsEffectivelyVisible &&
                                 border.Classes.Contains(className))
                .ToList();

        var index = items.IndexOf(current);
        if (index < 0)
        {
            return null;
        }

        // Columns advance right-to-left in an RTL grid, so Left must move to the next item and
        // Right to the previous one. Up and Down keep their physical meaning.
        var rightToLeft = viewModel.IsRightToLeft;
        var step = key switch
        {
            Key.Left => rightToLeft ? 1 : -1,
            Key.Right => rightToLeft ? -1 : 1,
            Key.Up => -1,
            Key.Down => 1,
            _ => 0,
        };

        if (key is Key.Up or Key.Down && !isList)
        {
            step *= Math.Max(1, viewModel.GridColumns);
        }

        if (key is Key.Left or Key.Right && isList)
        {
            return null;
        }

        var target = index + step;
        if (target >= 0 && target < items.Count)
        {
            items[target].Focus();
            return items[target];
        }

        return null;
    }

    /// <summary>
    /// Shows a modal dialog and returns keyboard focus to the control that opened it, so a
    /// keyboard user never loses their place in the shell after closing a dialog.
    /// </summary>
    public async Task ShowDialogWithFocusRestoreAsync(Window dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        AppDirection.Apply(dialog);
        var invoker = FocusManager?.GetFocusedElement() as Control;
        try
        {
            await dialog.ShowDialog(this);
        }
        finally
        {
            RestoreFocus(invoker);
        }
    }

    private async Task<T> ShowDialogWithFocusRestoreAsync<T>(Window dialog, T fallback)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        AppDirection.Apply(dialog);
        var invoker = FocusManager?.GetFocusedElement() as Control;
        try
        {
            var result = await dialog.ShowDialog<object?>(this);
            return result is T value ? value : fallback;
        }
        finally
        {
            RestoreFocus(invoker);
        }
    }

    private static void RestoreFocus(Control? control)
    {
        if (control is null ||
            !control.Focusable ||
            !control.IsEffectivelyEnabled ||
            !control.IsEffectivelyVisible)
        {
            return;
        }

        Dispatcher.UIThread.Post(() => control.Focus(), DispatcherPriority.Input);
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
            await ShowDialogWithFocusRestoreAsync(new SettingsDialog(_settings, _libraryTransfer));
        }
        finally
        {
            _isSettingsOpen = false;
        }
    }

    private async void OnAboutRequested(object? sender, EventArgs e)
    {
        if (_about is null || _isAboutOpen)
        {
            return;
        }

        _isAboutOpen = true;
        try
        {
            await ShowDialogWithFocusRestoreAsync(new AboutWindow(_about));
        }
        finally
        {
            _isAboutOpen = false;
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
            await ShowDialogWithFocusRestoreAsync(dialog);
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
            _isChannelDialogOpen ||
            DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        var viewModel = new ChannelEditorViewModel(
            _localization,
            _channelManager.Categories,
            existing: null,
            (draft, metadata) => _channelManager.CreateAsync(draft, metadata),
            _avatars,
            _youtube,
            shell.CategorySort);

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
            _youtube,
            shell.CategorySort);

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

        var ids = shell.HasMultipleSelection && shell.IsSelected(e.ChannelId)
            ? shell.SelectedChannels
                .Where(item => item.CanModify)
                .Select(item => item.Channel.Id)
                .Distinct()
                .ToArray()
            : new[] { channel.Id };

        if (ids.Length > 1)
        {
            var channels = ids
                .Select(shell.FindChannel)
                .Where(item => item is { IsSample: false })
                .Select(item => item!)
                .ToList();

            var bulk = ChannelDeleteViewModel.ForChannels(
                _localization,
                channels,
                () => shell.DeleteChannelsAsync(ids));

            await ShowChannelDialogAsync(new ChannelDeleteDialog(bulk));
            return;
        }

        var viewModel = new ChannelDeleteViewModel(
            _localization,
            channel,
            () => _channelManager.DeleteAsync(channel.Id));

        await ShowChannelDialogAsync(new ChannelDeleteDialog(viewModel));
    }

    /// <summary>
    /// A collective Change category acts on every modifiable member of the selection in visible
    /// order. A single click outside the selection falls back to just that channel.
    /// </summary>
    internal IReadOnlyList<Guid> ResolveCategoryChangeIds(Guid channelId)
    {
        if (DataContext is not MainWindowViewModel shell ||
            !shell.HasMultipleSelection ||
            !shell.IsSelected(channelId))
        {
            return new[] { channelId };
        }

        return shell.SelectedChannels
            .Where(item => item.CanModify)
            .Select(item => item.Channel.Id)
            .Distinct()
            .ToArray();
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

        if (ResolveCategoryChangeIds(e.ChannelId) is { Count: > 1 } ids)
        {
            var first = shell.FindChannel(ids[0]);
            if (first is null)
            {
                return;
            }

            var group = new ChannelCategoryViewModel(
                _localization,
                shell.CreateCategoryOptions(),
                currentCategoryId: null,
                shell.SelectionSummary,
                categoryId => Task.FromResult(
                    shell.MoveChannelsToCategory(ids, categoryId)
                        ? ChannelSaveResult.Success(first)
                        : ChannelSaveResult.Fail(ChannelValidationError.NotFound)));

            await ShowChannelDialogAsync(new ChannelCategoryDialog(group));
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
    protected virtual Task LaunchChannelUriAsync(Uri uri) =>
        ExternalLauncher.LaunchUriAsync(TopLevel.GetTopLevel(this), uri);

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
            await ShowDialogWithFocusRestoreAsync(dialog);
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
            return await ShowDialogWithFocusRestoreAsync(dialog, fallback);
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
    /// Pointer press semantics for a card or row. A plain press on an unselected item selects it;
    /// a plain press on an already-selected item keeps the group and defers the collapse until
    /// release. Ctrl and Shift keep their usual toggle/range behavior. Right-click keeps a group
    /// when the clicked item belongs to it, otherwise it selects only the clicked item.
    /// </summary>
    private void OnChannelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ClearPendingChannelDrag();

        if (IsInsideButton(e.Source))
        {
            return;
        }

        if (DataContext is not MainWindowViewModel viewModel ||
            sender is not Control { DataContext: ChannelViewModel channel })
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (point.Properties.IsRightButtonPressed)
        {
            if (!viewModel.IsSelected(channel.Channel.Id))
            {
                viewModel.SelectOnly(channel);
            }

            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (control)
        {
            viewModel.ToggleSelection(channel);
        }
        else if (shift)
        {
            viewModel.ExtendSelectionTo(channel);
        }
        else if (!viewModel.IsSelected(channel.Channel.Id))
        {
            viewModel.SelectOnly(channel);
        }
        else
        {
            // Keep the group for a possible drag; collapse only if this turns out to be a click.
            _pendingSelectionCollapse = channel;
        }

        if (channel.CanModify && _channelManager is not null && viewModel.IsSelected(channel.Channel.Id))
        {
            _pressedChannel = channel;
            _pressedChannelEvent = e;
            _pressedChannelPosition = e.GetPosition(this);
        }
    }

    /// <summary>
    /// Turns a pressed channel into a drag only after the pointer has travelled far enough, so a
    /// single click or a double click never starts one. Dropping on a card reorders; dropping on a
    /// sidebar category moves the channel there.
    /// </summary>
    private async void OnChannelPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedChannel is null || _pressedChannelEvent is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ClearPendingChannelDrag();
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _pressedChannelPosition.X) < DragThreshold &&
            Math.Abs(position.Y - _pressedChannelPosition.Y) < DragThreshold)
        {
            return;
        }

        var channel = _pressedChannel;
        var pressedEvent = _pressedChannelEvent;
        ClearPendingChannelDrag();

        if (!channel.CanModify || _channelManager is null ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var draggedIds = viewModel.BeginChannelDrag(channel);
        if (draggedIds.Count == 0)
        {
            return;
        }

        _draggedChannelIds = draggedIds;
        _draggedChannel = channel;
        _dropLayout = null;
        _draggedChannels.Clear();
        foreach (var id in draggedIds)
        {
            var item = viewModel.VisibleChannels.FirstOrDefault(candidate => candidate.Channel.Id == id);
            if (item is not null)
            {
                item.IsDragging = true;
                _draggedChannels.Add(item);
            }
        }

        var data = ChannelDragPayload.Create(draggedIds);

        try
        {
            await DragDrop.DoDragDropAsync(pressedEvent, data, DragDropEffects.Move);
        }
        finally
        {
            // Escape cancels the operation without a Drop event; always restore the layout here.
            EndChannelDragFeedback();
        }
    }

    private void OnChannelPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var collapseTo = _pendingSelectionCollapse;
        ClearPendingChannelDrag();

        if (collapseTo is not null && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectOnly(collapseTo);
        }
    }

    /// <summary>
    /// A lost pointer capture or an interrupted gesture is not a click: clear the deferred
    /// collapse and any armed drag without changing the selection.
    /// </summary>
    private void OnChannelPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) =>
        ClearPendingChannelDrag();

    private void OnGridScrollDragOver(object? sender, DragEventArgs e) =>
        OnChannelDragOver(GridScroll, e);

    private void OnListScrollDragOver(object? sender, DragEventArgs e) =>
        OnChannelDragOver(ListScroll, e);

    private void OnGridScrollDragLeave(object? sender, DragEventArgs e) =>
        OnChannelDragLeave(GridScroll, e);

    private void OnListScrollDragLeave(object? sender, DragEventArgs e) =>
        OnChannelDragLeave(ListScroll, e);

    private void OnGridScrollDrop(object? sender, DragEventArgs e) =>
        OnChannelDrop(GridScroll, e);

    private void OnListScrollDrop(object? sender, DragEventArgs e) =>
        OnChannelDrop(ListScroll, e);

    /// <summary>
    /// Tracks a channel drag over either library view. The slot comes from the fixed grid captured
    /// at drag start, never from the cards that the ghost itself moves, so the ghost can never feed
    /// back into its own position and flicker.
    /// </summary>
    private void OnChannelDragOver(ScrollViewer scroll, DragEventArgs e)
    {
        if (!TryReadValidChannelDragIds(e.DataTransfer, requireVisible: true, out var draggedIds) ||
            draggedIds.Count == 0 ||
            DataContext is not MainWindowViewModel viewModel ||
            !viewModel.IsSortPersonalized ||
            scroll.Content is not ItemsControl items)
        {
            ClearChannelDropPreviewFeedback();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        _draggedChannelIds = draggedIds;
        ClearCategoryDropIndicators();
        _dropScroll = scroll;
        _dropPointerInScroll = e.GetPosition(scroll);

        var slot = ComputeChannelDropSlot(items, scroll, viewModel, _dropPointerInScroll);
        var changed = slot >= 0 &&
                      (slot != viewModel.DropPreviewIndex || !viewModel.HasChannelDropPreview);
        var origins = changed ? CaptureCardOrigins(items) : null;

        if (slot >= 0 && viewModel.ShowChannelDropPreview(draggedIds, slot))
        {
            if (origins is not null)
            {
                ScheduleShiftAnimation(items, origins);
            }

            UpdateDropAutoScroll(scroll, _dropPointerInScroll);
            e.DragEffects = DragDropEffects.Move;
        }
        else
        {
            StopDropAutoScroll();
            viewModel.ClearChannelDropPreview();
            e.DragEffects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnChannelDragLeave(ScrollViewer scroll, DragEventArgs e)
    {
        // Moving over a card child can surface a leave even though the pointer is still inside the
        // library. Only a genuine exit (the sidebar, the toolbar) clears the ghost.
        var position = e.GetPosition(scroll);
        if (position.X >= 0 &&
            position.Y >= 0 &&
            position.X <= scroll.Bounds.Width &&
            position.Y <= scroll.Bounds.Height)
        {
            return;
        }

        ClearChannelDropPreviewFeedback();
    }

    private void OnChannelDrop(ScrollViewer scroll, DragEventArgs e)
    {
        if (!TryReadValidChannelDragIds(e.DataTransfer, requireVisible: true, out var draggedIds) ||
            draggedIds.Count == 0 ||
            DataContext is not MainWindowViewModel viewModel ||
            !viewModel.IsSortPersonalized ||
            scroll.Content is not ItemsControl items)
        {
            ClearChannelDropPreviewFeedback();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        _draggedChannelIds = draggedIds;
        var slot = ComputeChannelDropSlot(items, scroll, viewModel, e.GetPosition(scroll));
        var accepted = slot >= 0 && viewModel.ShowChannelDropPreview(draggedIds, slot);
        if (accepted)
        {
            viewModel.CompleteChannelDropPreview();
        }
        else
        {
            viewModel.ClearChannelDropPreview();
        }

        ClearCategoryDropIndicators();
        StopDropAutoScroll();
        _dropScroll = null;
        e.DragEffects = accepted ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>
    /// Reads the authoritative channel payload and removes malformed, duplicate, unknown, sample
    /// and (for reordering) currently invisible IDs. A missing or wholly invalid payload is an
    /// empty result, never a fallback to the item under the pointer.
    /// </summary>
    private bool TryReadValidChannelDragIds(
        IDataTransfer? transfer,
        bool requireVisible,
        out IReadOnlyList<Guid> ids)
    {
        ids = Array.Empty<Guid>();
        if (!ChannelDragPayload.TryRead(transfer, out var payload))
        {
            return false;
        }

        ids = ValidateChannelDragIds(payload, requireVisible);
        return ids.Count > 0;
    }

    /// <summary>
    /// Removes unknown, sample and (when reordering) currently invisible IDs from a payload while
    /// preserving the payload's visible order. Used by every drop path so they cannot diverge.
    /// </summary>
    private IReadOnlyList<Guid> ValidateChannelDragIds(
        IReadOnlyList<Guid> payload,
        bool requireVisible)
    {
        if (_channelManager is null || DataContext is not MainWindowViewModel viewModel)
        {
            return Array.Empty<Guid>();
        }

        var visible = requireVisible
            ? viewModel.VisibleChannels.Select(channel => channel.Channel.Id).ToHashSet()
            : null;
        var valid = new List<Guid>(payload.Count);
        foreach (var id in payload)
        {
            var channel = _channelManager.FindChannel(id);
            if (channel is null || channel.IsSample || (visible is not null && !visible.Contains(id)))
            {
                continue;
            }

            valid.Add(id);
        }

        return valid;
    }

    private int ComputeChannelDropSlot(
        ItemsControl items,
        ScrollViewer scroll,
        MainWindowViewModel viewModel,
        Point pointerInScroll)
    {
        var movedCount = _draggedChannelIds.Count;
        var previewing = movedCount > 0 || viewModel.HasChannelDropPreview;
        var restCount = movedCount > 0
            ? Math.Max(0, viewModel.VisibleChannels.Count - movedCount)
            : previewing
                ? Math.Max(0, viewModel.DropPreviewOrderCount - 1)
                : viewModel.VisibleChannels.Count;

        var cellCount = previewing ? restCount + 1 : restCount;
        if (cellCount <= 0)
        {
            return -1;
        }

        _dropLayout ??= CaptureDropLayout(items, viewModel);
        var layout = _dropLayout;
        if (layout is null)
        {
            return -1;
        }

        var columns = viewModel.IsGridView ? Math.Max(1, viewModel.GridColumns) : 1;
        if (layout.Columns != columns)
        {
            // The window resized mid-drag; rebuild from the current realized cards.
            layout = CaptureDropLayout(items, viewModel);
            _dropLayout = layout;
            if (layout is null)
            {
                return -1;
            }
        }

        // One coordinate space: the pointer arrives in the scroll viewport and is mapped into
        // the same content coordinates the layout was captured in. TranslatePoint applies the
        // framework transform (scroll offset, margins and any RTL mirror) exactly once, so the
        // vertical scrollbar moving to the left in RTL is already accounted for.
        var pointer = scroll.TranslatePoint(pointerInScroll, items) ?? pointerInScroll;
        var previous = viewModel.HasChannelDropPreview ? viewModel.DropPreviewIndex : -1;
        return layout.ComputeSlot(pointer, cellCount, previous, hysteresis: 6);
    }

    /// <summary>
    /// Captures the uniform cell geometry once. The presentation index comes from the flattened
    /// rows, which works whether or not a preview is currently projected.
    /// </summary>
    private static ChannelDropLayout? CaptureDropLayout(
        ItemsControl items,
        MainWindowViewModel viewModel)
    {
        foreach (var card in items.GetVisualDescendants().OfType<Border>())
        {
            if (card.DataContext is not ChannelViewModel channel ||
                !(card.Classes.Contains("channelCard") || card.Classes.Contains("channelRow")) ||
                card.Bounds.Width <= 0 ||
                card.Bounds.Height <= 0 ||
                card.TranslatePoint(default, items) is not { } translated)
            {
                continue;
            }

            var index = PresentationIndex(viewModel, channel);
            if (index < 0)
            {
                continue;
            }

            var shift = card.RenderTransform as TranslateTransform;
            var origin = shift is null
                ? translated
                : new Point(translated.X - shift.X, translated.Y - shift.Y);
            var columns = viewModel.IsGridView ? Math.Max(1, viewModel.GridColumns) : 1;
            return ChannelDropLayout.Capture(
                columns,
                card.Bounds.Size,
                card.Margin,
                index,
                origin);
        }

        return null;
    }

    private static int PresentationIndex(MainWindowViewModel viewModel, ChannelViewModel channel)
    {
        var index = 0;
        foreach (var row in viewModel.ListRows)
        {
            foreach (var item in row.Channels)
            {
                if (ReferenceEquals(item, channel))
                {
                    return index;
                }

                index++;
            }
        }

        return -1;
    }

    private static Dictionary<Guid, Point> CaptureCardOrigins(ItemsControl items)
    {
        var origins = new Dictionary<Guid, Point>();
        foreach (var card in items.GetVisualDescendants().OfType<Border>())
        {
            if (card.DataContext is not ChannelViewModel { IsDropPlaceholder: false } channel ||
                !(card.Classes.Contains("channelCard") || card.Classes.Contains("channelRow")) ||
                card.TranslatePoint(default, items) is not { } origin)
            {
                continue;
            }

            var shift = card.RenderTransform as TranslateTransform;
            origins[channel.Channel.Id] = shift is null
                ? origin
                : new Point(origin.X - shift.X, origin.Y - shift.Y);
        }

        return origins;
    }

    /// <summary>
    /// Slides the cards that changed place after the ghost moved. Only realized cards animate:
    /// the virtualizer keeps the rest out of the visual tree, so a 2,000-channel library never
    /// pays for off-screen work. Reduced motion and very large jumps snap instead.
    /// </summary>
    private void ScheduleShiftAnimation(ItemsControl items, Dictionary<Guid, Point> origins)
    {
        if (_reducedMotion)
        {
            return;
        }

        var generation = ++_shiftAnimationGeneration;
        Dispatcher.UIThread.Post(
            () => AnimateShiftedCards(items, origins, generation),
            DispatcherPriority.Render);
    }

    private void AnimateShiftedCards(
        ItemsControl items,
        Dictionary<Guid, Point> origins,
        int generation)
    {
        if (generation != _shiftAnimationGeneration)
        {
            return;
        }

        foreach (var card in items.GetVisualDescendants().OfType<Border>())
        {
            if (card.DataContext is not ChannelViewModel { IsDropPlaceholder: false } channel ||
                !(card.Classes.Contains("channelCard") || card.Classes.Contains("channelRow")) ||
                !origins.TryGetValue(channel.Channel.Id, out var previous) ||
                card.TranslatePoint(default, items) is not { } current)
            {
                continue;
            }

            var existing = card.RenderTransform as TranslateTransform;
            if (existing is not null)
            {
                current = new Point(current.X - existing.X, current.Y - existing.Y);
            }

            var dx = previous.X - current.X;
            var dy = previous.Y - current.Y;
            if (!ChannelDropAnimation.ShouldAnimate(
                    _reducedMotion,
                    dx,
                    dy,
                    ShiftAnimationMaxDistance))
            {
                continue;
            }

            var transform = new TranslateTransform(dx, dy)
            {
                Transitions = new Transitions
                {
                    new DoubleTransition
                    {
                        Property = TranslateTransform.XProperty,
                        Duration = ShiftAnimationDuration,
                        Easing = new CubicEaseOut(),
                    },
                    new DoubleTransition
                    {
                        Property = TranslateTransform.YProperty,
                        Duration = ShiftAnimationDuration,
                        Easing = new CubicEaseOut(),
                    },
                },
            };

            card.RenderTransform = transform;
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (ReferenceEquals(card.RenderTransform, transform))
                    {
                        transform.X = 0;
                        transform.Y = 0;
                    }
                },
                DispatcherPriority.Background);
        }
    }

    private void UpdateDropAutoScroll(ScrollViewer scroll, Point pointer)
    {
        _dropAutoScrollSpeed = ChannelDropAutoScroll.Speed(
            pointer.Y,
            scroll.Viewport.Height,
            DropAutoScrollEdge,
            DropAutoScrollMaxSpeed);

        if (Math.Abs(_dropAutoScrollSpeed) < 0.01)
        {
            StopDropAutoScroll();
            return;
        }

        _dropScroll = scroll;
        _dropAutoScrollTimer ??= CreateDropAutoScrollTimer();
        if (!_dropAutoScrollTimer.IsEnabled)
        {
            _dropAutoScrollTimer.Start();
        }
    }

    private DispatcherTimer CreateDropAutoScrollTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += OnDropAutoScrollTick;
        return timer;
    }

    private void StopDropAutoScroll()
    {
        if (_dropAutoScrollTimer is { IsEnabled: true })
        {
            _dropAutoScrollTimer.Stop();
        }

        _dropAutoScrollSpeed = 0;
    }

    private void OnDropAutoScrollTick(object? sender, EventArgs e)
    {
        if (_draggedChannelIds.Count == 0 ||
            _dropScroll is not { } scroll ||
            DataContext is not MainWindowViewModel viewModel ||
            !viewModel.IsSortPersonalized)
        {
            StopDropAutoScroll();
            return;
        }

        var maxOffset = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
        var target = Math.Clamp(scroll.Offset.Y + _dropAutoScrollSpeed, 0, maxOffset);
        if (Math.Abs(target - scroll.Offset.Y) < 0.5)
        {
            StopDropAutoScroll();
            return;
        }

        scroll.Offset = new Vector(scroll.Offset.X, target);

        // New rows realize after the scroll. Recompute once that layout pass has run so the ghost
        // follows the cards, not the stale viewport.
        Dispatcher.UIThread.Post(
            RefreshDropPreviewAfterScroll,
            DispatcherPriority.Loaded);
    }

    private void RefreshDropPreviewAfterScroll()
    {
        if (_draggedChannelIds.Count == 0 ||
            _dropScroll is not { } scroll ||
            DataContext is not MainWindowViewModel viewModel ||
            !viewModel.IsSortPersonalized ||
            scroll.Content is not ItemsControl items)
        {
            return;
        }

        var slot = ComputeChannelDropSlot(items, scroll, viewModel, _dropPointerInScroll);
        if (slot >= 0 && viewModel.ShowChannelDropPreview(_draggedChannelIds, slot))
        {
            return;
        }

        StopDropAutoScroll();
        viewModel.ClearChannelDropPreview();
    }

    private void ClearChannelDropPreviewFeedback()
    {
        _shiftAnimationGeneration++;
        StopDropAutoScroll();
        _dropScroll = null;
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ClearChannelDropPreview();
        }
    }

    private void EndChannelDragFeedback()
    {
        ClearChannelDropPreviewFeedback();
        ClearCategoryDropIndicators();
        _draggedChannelIds = Array.Empty<Guid>();
        _dropLayout = null;
        foreach (var dragged in _draggedChannels)
        {
            dragged.IsDragging = false;
        }

        _draggedChannels.Clear();
        if (_draggedChannel is { } draggedChannel)
        {
            draggedChannel.IsDragging = false;
            _draggedChannel = null;
        }
    }

    /// <summary>Applies a card-to-card drop through the shell; exposed to headless tests.</summary>
    internal bool ApplyChannelReorderDrop(Guid movedId, Guid targetId, bool placeAfter) =>
        DataContext is MainWindowViewModel viewModel &&
        viewModel.ReorderChannel(movedId, targetId, placeAfter);

    /// <summary>Applies a slot drop through the shell; exposed to headless tests.</summary>
    internal bool ApplyChannelReorderDropIndex(Guid movedId, int slot) =>
        DataContext is MainWindowViewModel viewModel &&
        viewModel.ShowChannelDropPreview(movedId, slot) &&
        viewModel.CompleteChannelDropPreview();

    /// <summary>
    /// Applies the authoritative drag payload to a reorder slot exactly like the real drop handler:
    /// read, validate, preview and complete from the same IDs. Exposed to headless tests.
    /// </summary>
    internal bool ApplyChannelReorderDrop(IDataTransfer transfer, int slot)
    {
        if (!TryReadValidChannelDragIds(transfer, requireVisible: true, out var ids) ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return false;
        }

        return viewModel.ShowChannelDropPreview(ids, slot) &&
               viewModel.CompleteChannelDropPreview();
    }

    /// <summary>Shows the same ghost the pointer would show; exposed to headless tests.</summary>
    internal bool PreviewChannelDropAt(Guid movedId, int slot) =>
        DataContext is MainWindowViewModel viewModel &&
        viewModel.ShowChannelDropPreview(movedId, slot);

    /// <summary>Clears the ghost like an outside drop or Escape; exposed to headless tests.</summary>
    internal void CancelChannelDropPreview() => ClearChannelDropPreviewFeedback();

    /// <summary>Runs the capture-loss cleanup path; exposed to headless tests.</summary>
    internal void NotifyPointerCaptureLostForTest() => ClearPendingChannelDrag();

    /// <summary>Runs the window-deactivation cleanup path; exposed to headless tests.</summary>
    internal void NotifyWindowDeactivatedForTest() => OnWindowDeactivated(this, EventArgs.Empty);

    /// <summary>
    /// Maps a point in a library viewport to the same slot the drag handlers would use. Exposed to
    /// headless tests so wrapped rows, partial rows and the ghost gap can be checked against the
    /// realized controls instead of a hand-built rectangle list.
    /// </summary>
    internal int ComputeChannelDropSlotForTest(ScrollViewer scroll, Point pointInScroll) =>
        scroll.Content is ItemsControl items && DataContext is MainWindowViewModel viewModel
            ? ComputeChannelDropSlot(items, scroll, viewModel, pointInScroll)
            : -1;

    /// <summary>
    /// Runs the real drag-over handler against a point expressed in window coordinates, exactly
    /// as the platform converts a pointer position for <see cref="DragEventArgs.GetPosition"/>.
    /// Exposed to headless tests so the whole transform chain is covered, not just the pure math.
    /// </summary>
    internal int DragOverForTest(
        ScrollViewer scroll,
        IReadOnlyList<Guid> draggedIds,
        Point pointInWindow)
    {
        var data = ChannelDragPayload.Create(draggedIds);
        var args = new DragEventArgs(null, data, this, pointInWindow, KeyModifiers.None);
        OnChannelDragOver(scroll, args);
        return DataContext is MainWindowViewModel viewModel && viewModel.HasChannelDropPreview
            ? viewModel.DropPreviewIndex
            : -1;
    }

    /// <summary>
    /// Runs the sidebar channel-drag feedback path for a category, which must hide the grid ghost.
    /// Exposed to headless tests.
    /// </summary>
    internal bool CategoryDragOverForTest(
        NavigationItemViewModel target,
        IReadOnlyList<Guid> draggedIds)
    {
        var data = ChannelDragPayload.Create(draggedIds);
        var args = new DragEventArgs(null, data, this, default, KeyModifiers.None);
        ShowChannelCategoryDropFeedback(target, args);
        return target.IsDropTarget;
    }

    /// <summary>
    /// Runs the real drop handler against a point in window coordinates, using the same payload
    /// and slot projection as a platform drop. Exposed to headless tests.
    /// </summary>
    internal bool DropForTest(
        ScrollViewer scroll,
        IReadOnlyList<Guid> draggedIds,
        Point pointInWindow)
    {
        var data = ChannelDragPayload.Create(draggedIds);
        var args = new DragEventArgs(null, data, this, pointInWindow, KeyModifiers.None);
        OnChannelDrop(scroll, args);
        return args.DragEffects == DragDropEffects.Move;
    }

    /// <summary>Ends any test drag, clearing the ghost, auto-scroll timer and captured layout.</summary>
    internal void EndChannelDragForTest() => EndChannelDragFeedback();

    /// <summary>Applies a sidebar category drop through the shell; exposed to headless tests.</summary>
    internal bool ApplyChannelCategoryDrop(Guid channelId, NavigationItemViewModel target) =>
        ApplyChannelCategoryDrop(new[] { channelId }, target);

    /// <summary>
    /// Applies the authoritative drag payload to a category exactly like the real drop handler.
    /// Exposed to headless tests.
    /// </summary>
    internal bool ApplyChannelCategoryDrop(IDataTransfer transfer, NavigationItemViewModel target) =>
        TryReadValidChannelDragIds(transfer, requireVisible: false, out var ids) &&
        ApplyChannelCategoryDrop(ids, target);

    /// <summary>
    /// Applies the authoritative drag payload to a sidebar category in one bulk save. Every ID is
    /// validated first, so malformed, unknown and sample entries never reach the manager.
    /// </summary>
    internal bool ApplyChannelCategoryDrop(
        IReadOnlyList<Guid> channelIds,
        NavigationItemViewModel target)
    {
        ArgumentNullException.ThrowIfNull(channelIds);

        if (target.Kind != NavigationKind.Category ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return false;
        }

        var ids = ValidateChannelDragIds(channelIds, requireVisible: false);
        return ids.Count > 0 && viewModel.MoveChannelsToCategory(ids, target.CategoryId);
    }

    private void ClearPendingChannelDrag()
    {
        _pressedChannel = null;
        _pressedChannelEvent = null;
        _pendingSelectionCollapse = null;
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
            ClearCategoryDropIndicators();
        }
    }

    private void OnCategoryPointerReleased(object? sender, PointerReleasedEventArgs e) => ClearPendingDrag();

    private void OnCategoryDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Control control ||
            control.DataContext is not NavigationItemViewModel target)
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        // A channel dragged over the sidebar asks for a category move, not a category reorder.
        if (ChannelDragPayload.TryRead(e.DataTransfer, out _))
        {
            ShowChannelCategoryDropFeedback(target, e);
            return;
        }

        if (_draggedCategoryId is null ||
            !target.CanReorder ||
            target.CategoryId is null ||
            string.Equals(target.CategoryId, _draggedCategoryId, StringComparison.Ordinal))
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var before = e.GetPosition(control).Y < control.Bounds.Height / 2;
        ShowCategoryDropIndicator(target, before);
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void OnCategoryDragLeave(object? sender, DragEventArgs e)
    {
        if (sender is Control { DataContext: NavigationItemViewModel target } &&
            ReferenceEquals(target, _dropTarget))
        {
            ClearCategoryDropIndicators();
        }
    }

    private void OnCategoryDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Control control ||
            control.DataContext is not NavigationItemViewModel target)
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        if (TryReadValidChannelDragIds(e.DataTransfer, requireVisible: false, out var channelIds))
        {
            ClearChannelDropPreviewFeedback();
            ClearCategoryDropIndicators();
            var moved = ApplyChannelCategoryDrop(channelIds, target);
            e.DragEffects = moved ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (_draggedCategoryId is null ||
            _categoryManager is null ||
            !target.CanReorder ||
            target.CategoryId is null)
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var sourceId = _draggedCategoryId;
        var before = e.GetPosition(control).Y < control.Bounds.Height / 2;
        ClearCategoryDropIndicators();

        MoveCategory(sourceId, target.CategoryId, before);
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
    }

    /// <summary>
    /// Highlights a sidebar category while a channel hovers over it. The active category is skipped
    /// so a drop only ever shows feedback when it would actually move the channel.
    /// </summary>
    private void ShowChannelCategoryDropFeedback(NavigationItemViewModel target, DragEventArgs e)
    {
        ClearChannelDropPreviewFeedback();

        if (!TryReadValidChannelDragIds(e.DataTransfer, requireVisible: false, out var ids))
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        var moving = ids
            .Select(id => _channelManager?.FindChannel(id))
            .Where(item => item is { IsSample: false })
            .Select(item => item!)
            .ToList();

        if (moving.Count == 0 ||
            target.Kind != NavigationKind.Category ||
            moving.All(item => string.Equals(item.CategoryId, target.CategoryId, StringComparison.Ordinal)))
        {
            ClearCategoryDropIndicators();
            e.DragEffects = DragDropEffects.None;
            return;
        }

        ShowCategoryDropTarget(target);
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

    private void ShowCategoryDropIndicator(NavigationItemViewModel target, bool before)
    {
        if (!ReferenceEquals(target, _dropTarget))
        {
            ClearCategoryDropIndicators();
            _dropTarget = target;
        }

        target.IsDropTarget = false;
        target.ShowDropBefore = before;
        target.ShowDropAfter = !before;
    }

    private void ShowCategoryDropTarget(NavigationItemViewModel target)
    {
        if (!ReferenceEquals(target, _dropTarget))
        {
            ClearCategoryDropIndicators();
            _dropTarget = target;
        }

        target.ShowDropBefore = false;
        target.ShowDropAfter = false;
        target.IsDropTarget = true;
    }

    private void ClearCategoryDropIndicators()
    {
        if (_dropTarget is null)
        {
            return;
        }

        _dropTarget.ShowDropBefore = false;
        _dropTarget.ShowDropAfter = false;
        _dropTarget.IsDropTarget = false;
        _dropTarget = null;
    }

    private void ClearPendingDrag()
    {
        _pressedCategory = null;
        _pressedEvent = null;
    }
}
