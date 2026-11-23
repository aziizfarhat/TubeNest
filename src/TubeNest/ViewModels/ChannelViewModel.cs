using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Models;

namespace TubeNest.ViewModels;

/// <summary>
/// Display wrapper for a <see cref="Channel"/>. The same instance is shown by both the
/// grid and the list view, so selection and content never diverge.
/// </summary>
public sealed partial class ChannelViewModel : ViewModelBase
{
    public ChannelViewModel(Channel channel)
    {
        Channel = channel ?? throw new ArgumentNullException(nameof(channel));
    }

    public Channel Channel { get; }

    public string DisplayName => Channel.DisplayName;

    public string? Handle => Channel.Handle;

    public bool IsFavorite => Channel.IsFavorite;

    /// <summary>First letter or digit of the display name, used by the avatar placeholder.</summary>
    public string Initial => ComputeInitial(Channel.DisplayName);

    /// <summary>Localized category name, assigned by the parent view model.</summary>
    [ObservableProperty]
    private string _categoryName = string.Empty;

    /// <summary>True for the single selected channel. Drives the selection visuals in both views.</summary>
    [ObservableProperty]
    private bool _isSelected;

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
