using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>
/// Drives the create/edit category dialog: name, optional translations, icon and color.
/// The actual save is a callback into <see cref="CategoryManager"/>, so validation and
/// persistence stay outside the view model.
/// </summary>
public sealed partial class CategoryEditorViewModel : ViewModelBase
{
    private readonly ILocalizationService _localization;
    private readonly Func<CategoryDraft, CategoryValidationResult> _save;
    private readonly Category? _existing;

    [ObservableProperty]
    private string _baseName = string.Empty;

    [ObservableProperty]
    private string _customColor = string.Empty;

    [ObservableProperty]
    private CategoryIconOption? _selectedIcon;

    [ObservableProperty]
    private CategoryColorOption? _selectedColor;

    [ObservableProperty]
    private IBrush? _colorPreviewBrush;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    public CategoryEditorViewModel(
        ILocalizationService localization,
        Category? existing,
        Func<CategoryDraft, CategoryValidationResult> save)
    {
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _existing = existing;

        Translations = new ObservableCollection<CategoryTranslationInput>(
            localization.AvailableLanguages.Select(info => new CategoryTranslationInput(
                info.Code,
                info.NativeName,
                existing is not null && existing.Translations.TryGetValue(info.Code, out var value)
                    ? value
                    : string.Empty)));

        Icons = CategoryIcons.All
            .Select(definition => new CategoryIconOption(
                definition.Key,
                CategoryVisuals.GetGeometry(definition.Key),
                localization["Category.Icon." + definition.Key]))
            .ToArray();

        Colors = CategoryColors.Palette
            .Select(value => new CategoryColorOption(value, CategoryVisuals.GetBrush(value)!))
            .ToArray();

        if (existing is not null)
        {
            BaseName = existing.BaseName;

            CategoryColorOption? paletteColor = null;
            var normalizedExisting = CategoryColors.Normalize(existing.Color);
            if (normalizedExisting is not null)
            {
                paletteColor = Colors.FirstOrDefault(option =>
                    string.Equals(option.Value, normalizedExisting, StringComparison.OrdinalIgnoreCase));
            }

            SelectedColor = paletteColor;
            CustomColor = paletteColor is null ? normalizedExisting ?? string.Empty : string.Empty;
        }
        else
        {
            SelectedColor = Colors.FirstOrDefault();
        }

        SelectedIcon = Icons.FirstOrDefault(option =>
                           string.Equals(option.Key, existing?.Icon, StringComparison.Ordinal))
                       ?? Icons.FirstOrDefault(option => option.Key == CategoryIcons.DefaultKey)
                       ?? Icons.FirstOrDefault();

        UpdateColorPreview();
    }

    /// <summary>Raised when the dialog should close; the flag tells whether a save happened.</summary>
    public event EventHandler<bool>? CloseRequested;

    public ObservableCollection<CategoryTranslationInput> Translations { get; }

    public IReadOnlyList<CategoryIconOption> Icons { get; }

    public IReadOnlyList<CategoryColorOption> Colors { get; }

    public bool IsEditing => _existing is not null;

    public string Title => _localization.Get(IsEditing ? "Category.EditTitle" : "Category.NewTitle");

    public string SaveLabel => _localization.Get("Category.Save");

    [RelayCommand]
    private void Save()
    {
        var draft = new CategoryDraft
        {
            BaseName = BaseName,
            Translations = Translations
                .Where(translation => !string.IsNullOrWhiteSpace(translation.Value))
                .ToDictionary(
                    translation => translation.Code,
                    translation => translation.Value,
                    StringComparer.OrdinalIgnoreCase),
            Icon = SelectedIcon?.Key,
            Color = string.IsNullOrWhiteSpace(CustomColor) ? SelectedColor?.Value : CustomColor,
        };

        var result = _save(draft);
        if (result.IsValid)
        {
            CloseRequested?.Invoke(this, true);
            return;
        }

        ErrorMessage = DescribeError(result.Error);
        HasError = true;
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);

    partial void OnSelectedColorChanged(CategoryColorOption? value)
    {
        // Choosing a palette swatch cancels a previously typed custom color.
        if (value is not null && !string.IsNullOrWhiteSpace(CustomColor))
        {
            CustomColor = string.Empty;
            return;
        }

        UpdateColorPreview();
    }

    partial void OnCustomColorChanged(string value) => UpdateColorPreview();

    private void UpdateColorPreview()
    {
        if (!string.IsNullOrWhiteSpace(CustomColor))
        {
            ColorPreviewBrush = CategoryVisuals.GetBrush(CustomColor);
            return;
        }

        ColorPreviewBrush = SelectedColor?.Brush;
    }

    private string DescribeError(CategoryValidationError error)
    {
        var key = error switch
        {
            CategoryValidationError.NameRequired => "Category.Error.NameRequired",
            CategoryValidationError.NameTooLong => "Category.Error.NameTooLong",
            CategoryValidationError.NameDuplicate => "Category.Error.NameDuplicate",
            CategoryValidationError.TranslationTooLong => "Category.Error.TranslationTooLong",
            CategoryValidationError.ColorInvalid => "Category.Error.ColorInvalid",
            CategoryValidationError.IconUnknown => "Category.Error.IconUnknown",
            CategoryValidationError.NotFound => "Category.Error.NotFound",
            CategoryValidationError.BuiltInNotEditable => "Category.Error.BuiltInNotEditable",
            CategoryValidationError.InvalidReassignment => "Category.Error.InvalidReassignment",
            _ => "Category.Error.SaveFailed",
        };

        var message = _localization.Get(key);
        return key is "Category.Error.NameTooLong" or "Category.Error.TranslationTooLong"
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, message, CategoryValidator.MaxNameLength)
            : message;
    }
}
