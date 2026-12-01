using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;

namespace TubeNest.ViewModels;

/// <summary>A selectable accent swatch in the settings dialog.</summary>
public sealed partial class AccentOption : ObservableObject
{
    public AccentOption(AccentPreset preset, LocalizedString label, ICommand selectCommand)
    {
        ArgumentNullException.ThrowIfNull(preset);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(selectCommand);

        Hex = preset.Hex;
        Label = label;
        SelectCommand = selectCommand;

        if (!AccentColorParser.TryParse(preset.Hex, out var color))
        {
            throw new ArgumentException($"The accent preset '{preset.Hex}' is not valid.", nameof(preset));
        }

        Swatch = new SolidColorBrush(color);
    }

    /// <summary>Canonical <c>#RRGGBB</c> value applied when the swatch is chosen.</summary>
    public string Hex { get; }

    /// <summary>Observable label, so the tooltip follows the active language.</summary>
    public LocalizedString Label { get; }

    /// <summary>Solid swatch shown inside the button.</summary>
    public IBrush Swatch { get; }

    public ICommand SelectCommand { get; }

    /// <summary>True for the preset matching the active accent.</summary>
    [ObservableProperty]
    private bool _isSelected;
}
