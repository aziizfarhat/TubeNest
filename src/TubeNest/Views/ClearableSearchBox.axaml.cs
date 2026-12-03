using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;

namespace TubeNest.Views;

/// <summary>
/// Reusable search field with a clear button that is visible only while it contains text. The
/// button is named and localized, reachable with Tab, activated with Space or Enter, and clearing
/// moves focus back to the text box so typing can continue immediately.
/// </summary>
public partial class ClearableSearchBox : UserControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<ClearableSearchBox, string?>(
            nameof(Text),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<ClearableSearchBox, string?>(nameof(Watermark));

    public static readonly StyledProperty<string?> TooltipTextProperty =
        AvaloniaProperty.Register<ClearableSearchBox, string?>(nameof(TooltipText));

    static ClearableSearchBox()
    {
        TextProperty.Changed.AddClassHandler<ClearableSearchBox>(
            (control, _) => control.UpdateClearVisibility());
    }

    public ClearableSearchBox()
    {
        InitializeComponent();
        ClearButton.Click += OnClearClick;
        UpdateClearVisibility();
    }

    /// <summary>Search text, bound two-way to the owning view model.</summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Localized placeholder and accessible name.</summary>
    public string? Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    /// <summary>Localized tooltip describing what the field filters.</summary>
    public string? TooltipText
    {
        get => GetValue(TooltipTextProperty);
        set => SetValue(TooltipTextProperty, value);
    }

    /// <summary>True while the field contains text; drives the clear button.</summary>
    public bool HasText => !string.IsNullOrEmpty(Text);

    /// <summary>The inner text box. Used by keyboard shortcuts and tests.</summary>
    public TextBox Input => SearchTextBox;

    /// <summary>The clear button. Focusable and testable.</summary>
    public Button ClearButtonControl => ClearButton;

    /// <summary>Clears the field and returns focus to it.</summary>
    public void ClearSearch()
    {
        SetCurrentValue(TextProperty, string.Empty);
        SearchTextBox.Focus();
    }

    /// <summary>Moves keyboard focus into the field, for Ctrl+F and dialog opening.</summary>
    public void FocusInput() => SearchTextBox.Focus();

    private void OnClearClick(object? sender, RoutedEventArgs args) => ClearSearch();

    private void UpdateClearVisibility()
    {
        if (ClearButton is not null)
        {
            ClearButton.IsVisible = HasText;
        }
    }
}
