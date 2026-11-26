using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using TubeNest.Services.Localization;

namespace TubeNest.ViewModels;

/// <summary>A selectable icon of the embedded set, with a localized name.</summary>
public sealed class CategoryIconOption
{
    public CategoryIconOption(string key, Geometry? geometry, LocalizedString label)
    {
        Key = key;
        Geometry = geometry;
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }

    public string Key { get; }

    public Geometry? Geometry { get; }

    public LocalizedString Label { get; }

    public override string ToString() => Label.Value;
}

/// <summary>A palette swatch offered by the category editor.</summary>
public sealed class CategoryColorOption
{
    public CategoryColorOption(string value, IBrush brush)
    {
        Value = value;
        Brush = brush;
    }

    /// <summary>Normalized <c>#RRGGBB</c> value.</summary>
    public string Value { get; }

    public IBrush Brush { get; }

    public override string ToString() => Value;
}

/// <summary>One language row of the translation editor.</summary>
public sealed partial class CategoryTranslationInput : ViewModelBase
{
    public CategoryTranslationInput(string code, string languageName, string value)
    {
        Code = code;
        LanguageName = languageName;
        _value = value;
    }

    public string Code { get; }

    /// <summary>Name of the language in that language, for example <c>Français</c>.</summary>
    public string LanguageName { get; }

    [ObservableProperty]
    private string _value;
}

/// <summary>A destination offered when deleting a category.</summary>
public sealed class CategoryDeleteTarget
{
    public CategoryDeleteTarget(string? categoryId, string displayName)
    {
        CategoryId = categoryId;
        DisplayName = displayName;
    }

    /// <summary><c>null</c> means Uncategorized.</summary>
    public string? CategoryId { get; }

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}
