using CommunityToolkit.Mvvm.ComponentModel;

namespace TubeNest.Services.Localization;

/// <summary>
/// An observable, localized value. XAML binds to <see cref="Value"/> through the
/// <c>{loc:Tr Key}</c> markup extension, so changing the language updates the UI
/// immediately without recreating views or restarting the app.
/// </summary>
public sealed class LocalizedString : ObservableObject
{
    private string _value;

    internal LocalizedString(string key, string value)
    {
        Key = key;
        _value = value;
    }

    /// <summary>The resource key this value was resolved from.</summary>
    public string Key { get; }

    public string Value
    {
        get => _value;
        internal set => SetProperty(ref _value, value);
    }

    public override string ToString() => Value;
}
