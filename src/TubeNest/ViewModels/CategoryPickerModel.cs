using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TubeNest.ViewModels;

/// <summary>
/// State of the searchable category picker: the full option list, the filtered view and the
/// highlighted entry used by keyboard navigation.
/// </summary>
public sealed partial class CategoryPickerModel : ObservableObject
{
    private readonly List<ChannelCategoryOption> _all = new();

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private ChannelCategoryOption? _selectedOption;

    [ObservableProperty]
    private ChannelCategoryOption? _highlightedOption;

    [ObservableProperty]
    private bool _isOpen;

    public ObservableCollection<ChannelCategoryOption> FilteredOptions { get; } = new();

    public string SelectedDisplayName => SelectedOption?.Name ?? string.Empty;

    /// <summary>Layout direction of the selected category, which may be an Arabic custom name.</summary>
    public Avalonia.Media.FlowDirection SelectedDisplayNameFlowDirection =>
        Helpers.TextDirection.FlowDirectionFor(SelectedDisplayName);

    public bool HasNoResults => FilteredOptions.Count == 0;

    partial void OnFilterTextChanged(string value) => Rebuild();

    partial void OnSelectedOptionChanged(ChannelCategoryOption? value)
    {
        OnPropertyChanged(nameof(SelectedDisplayName));
        OnPropertyChanged(nameof(SelectedDisplayNameFlowDirection));
        HighlightSelected();
    }

    partial void OnIsOpenChanged(bool value)
    {
        if (value)
        {
            FilterText = string.Empty;
            Rebuild();
            HighlightSelected();
        }
    }

    /// <summary>Replaces the options and keeps a valid selection.</summary>
    public void SetOptions(IEnumerable<ChannelCategoryOption>? options)
    {
        _all.Clear();
        if (options is not null)
        {
            _all.AddRange(options);
        }

        Rebuild();

        if (SelectedOption is null || !_all.Contains(SelectedOption))
        {
            SelectedOption = _all.FirstOrDefault();
        }

        HighlightSelected();
    }

    /// <summary>Selects an option without reopening the picker.</summary>
    public void SetSelected(ChannelCategoryOption? option)
    {
        SelectedOption = option;
        HighlightSelected();
    }

    /// <summary>Moves the keyboard highlight by <paramref name="delta"/>, wrapping around.</summary>
    public void MoveHighlight(int delta)
    {
        if (FilteredOptions.Count == 0)
        {
            return;
        }

        var index = HighlightedOption is null ? -1 : FilteredOptions.IndexOf(HighlightedOption);
        index = (index + delta + FilteredOptions.Count) % FilteredOptions.Count;
        HighlightedOption = FilteredOptions[index];
    }

    public void HighlightSelected()
    {
        HighlightedOption = SelectedOption is not null && FilteredOptions.Contains(SelectedOption)
            ? SelectedOption
            : FilteredOptions.FirstOrDefault();
    }

    private void Rebuild()
    {
        var filtered = CategoryFilter.Filter(_all, FilterText);
        FilteredOptions.Clear();
        foreach (var option in filtered)
        {
            FilteredOptions.Add(option);
        }

        OnPropertyChanged(nameof(HasNoResults));
        HighlightedOption = FilteredOptions.FirstOrDefault();
    }
}
