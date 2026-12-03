using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TubeNest.ViewModels;

namespace TubeNest.Views;

/// <summary>
/// Searchable category picker shared by the editor and change-category dialogs. Typing filters
/// the localized names, arrows move the highlight, Enter commits and Escape closes.
/// </summary>
public partial class CategoryPicker : UserControl
{
    public static readonly StyledProperty<IEnumerable<ChannelCategoryOption>?> OptionsProperty =
        AvaloniaProperty.Register<CategoryPicker, IEnumerable<ChannelCategoryOption>?>(nameof(Options));

    public static readonly StyledProperty<ChannelCategoryOption?> SelectedOptionProperty =
        AvaloniaProperty.Register<CategoryPicker, ChannelCategoryOption?>(
            nameof(SelectedOption),
            defaultBindingMode: BindingMode.TwoWay);

    private readonly CategoryPickerModel _model = new();
    private bool _syncing;

    static CategoryPicker()
    {
        OptionsProperty.Changed.AddClassHandler<CategoryPicker>(
            (picker, args) => picker.OnOptionsChanged(args));
        SelectedOptionProperty.Changed.AddClassHandler<CategoryPicker>(
            (picker, args) => picker.OnSelectedOptionChanged(args));
    }

    public CategoryPicker()
    {
        InitializeComponent();
        ContentRoot.DataContext = _model;
        _model.PropertyChanged += OnModelPropertyChanged;
    }

    public IEnumerable<ChannelCategoryOption>? Options
    {
        get => GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    public ChannelCategoryOption? SelectedOption
    {
        get => GetValue(SelectedOptionProperty);
        set => SetValue(SelectedOptionProperty, value);
    }

    /// <summary>Current search text; also used by tests.</summary>
    public string FilterText
    {
        get => _model.FilterText;
        set => _model.FilterText = value;
    }

    public IReadOnlyList<ChannelCategoryOption> FilteredOptions => _model.FilteredOptions;

    public bool IsOpen => _model.IsOpen;

    public void Open()
    {
        _model.IsOpen = true;
        Dispatcher.UIThread.Post(() => CategorySearchBox.FocusInput(), DispatcherPriority.Input);
    }

    public void Close() => _model.IsOpen = false;

    public void CommitHighlighted() => Commit(_model.HighlightedOption);

    public void FocusSearch()
    {
        if (_model.IsOpen)
        {
            CategorySearchBox.FocusInput();
        }
    }

    private void Commit(ChannelCategoryOption? option)
    {
        if (option is null)
        {
            return;
        }

        _model.SetSelected(option);
        SetCurrentValue(SelectedOptionProperty, option);
        Close();
    }

    private void OnOptionsChanged(AvaloniaPropertyChangedEventArgs args) =>
        _model.SetOptions(args.NewValue as IEnumerable<ChannelCategoryOption>);

    private void OnSelectedOptionChanged(AvaloniaPropertyChangedEventArgs args)
    {
        if (_syncing)
        {
            return;
        }

        _model.SetSelected(args.NewValue as ChannelCategoryOption);
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(CategoryPickerModel.SelectedOption) || _syncing)
        {
            return;
        }

        _syncing = true;
        SetCurrentValue(SelectedOptionProperty, _model.SelectedOption);
        _syncing = false;
    }

    private void OnToggleClick(object? sender, RoutedEventArgs args)
    {
        if (_model.IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs args)
    {
        switch (args.Key)
        {
            case Key.Down:
                _model.MoveHighlight(1);
                args.Handled = true;
                break;
            case Key.Up:
                _model.MoveHighlight(-1);
                args.Handled = true;
                break;
            case Key.Enter:
                CommitHighlighted();
                args.Handled = true;
                break;
            case Key.Escape:
                Close();
                args.Handled = true;
                break;
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs args)
    {
        switch (args.Key)
        {
            case Key.Enter:
                CommitHighlighted();
                args.Handled = true;
                break;
            case Key.Escape:
                Close();
                args.Handled = true;
                break;
        }
    }

    private void OnListPointerReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (args.InitialPressMouseButton == MouseButton.Left &&
            (args.Source as Control)?.DataContext is ChannelCategoryOption option)
        {
            Commit(option);
        }
    }

    private void OnPopupClosed(object? sender, EventArgs args) => _model.IsOpen = false;
}
