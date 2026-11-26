using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Asks where the channels of a to-be-deleted category should go. Deleting the category is only
/// possible through the callback, which performs the reassignment and deletion together.
/// </summary>
public sealed partial class CategoryDeleteViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<string?, CategoryValidationResult> _delete;

    [ObservableProperty]
    private CategoryDeleteTarget? _selectedTarget;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    public CategoryDeleteViewModel(
        ILocalizationService localization,
        Category category,
        int channelCount,
        IReadOnlyList<Category> categories,
        Func<string?, CategoryValidationResult> delete)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(categories);
        _delete = delete ?? throw new ArgumentNullException(nameof(delete));

        CategoryName = category.GetDisplayName(localization.CurrentLanguage);
        ChannelCount = channelCount;

        var targets = new List<CategoryDeleteTarget>
        {
            new(null, localization.Get("Nav.Uncategorized")),
        };
        targets.AddRange(categories
            .Where(option => !string.Equals(option.Id, category.Id, StringComparison.Ordinal))
            .Select(option => new CategoryDeleteTarget(
                option.Id,
                option.GetDisplayName(localization.CurrentLanguage))));

        Targets = new ObservableCollection<CategoryDeleteTarget>(targets);
        SelectedTarget = Targets[0];
    }

    /// <summary>Raised when the dialog should close; the flag tells whether the delete happened.</summary>
    public event EventHandler<bool>? CloseRequested;

    public string CategoryName { get; }

    public int ChannelCount { get; }

    public ObservableCollection<CategoryDeleteTarget> Targets { get; }

    public bool HasChannels => ChannelCount > 0;

    public string Title => string.Format(
        CultureInfo.CurrentCulture,
        _localization.Get("Category.DeleteTitle"),
        CategoryName);

    public string Summary
    {
        get
        {
            var key = ChannelCount switch
            {
                0 => "Category.DeleteChannels.None",
                1 => "Category.DeleteChannels.One",
                _ => "Category.DeleteChannels.Other",
            };

            return string.Format(CultureInfo.CurrentCulture, _localization.Get(key), ChannelCount);
        }
    }

    public string ConfirmLabel => _localization.Get("Category.DeleteConfirm");

    [RelayCommand]
    private void Delete()
    {
        var result = _delete(SelectedTarget?.CategoryId);
        if (result.IsValid)
        {
            CloseRequested?.Invoke(this, true);
            return;
        }

        ErrorMessage = _localization.Get(result.Error switch
        {
            CategoryValidationError.NotFound => "Category.Error.NotFound",
            CategoryValidationError.BuiltInNotEditable => "Category.Error.BuiltInNotEditable",
            CategoryValidationError.InvalidReassignment => "Category.Error.InvalidReassignment",
            _ => "Category.Error.SaveFailed",
        });
        HasError = true;
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}
