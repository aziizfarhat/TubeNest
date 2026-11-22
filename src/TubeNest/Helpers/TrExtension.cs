using Avalonia.Data;
using Avalonia.Markup.Xaml;
using TubeNest.Services.Localization;

namespace TubeNest.Helpers;

/// <summary>
/// <c>{loc:Tr App.Name}</c> — binds a text property to a localized resource and keeps it
/// up to date when the language changes.
/// </summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key) => Key = key;

    /// <summary>Localization resource key.</summary>
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrWhiteSpace(Key))
        {
            throw new InvalidOperationException("The {loc:Tr} markup extension requires a non-empty Key.");
        }

        return new Binding(nameof(LocalizedString.Value))
        {
            Source = LocalizationHost.Current[Key],
            Mode = BindingMode.OneWay,
        };
    }
}
