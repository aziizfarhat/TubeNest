namespace TubeNest.ViewModels;

/// <summary>A selectable UI language.</summary>
public sealed class LanguageOption
{
    public LanguageOption(string code, string displayName, string nativeName)
    {
        Code = code;
        DisplayName = displayName;
        NativeName = nativeName;
    }

    /// <summary>Stable language code, for example <c>en</c>.</summary>
    public string Code { get; }

    /// <summary>English name of the language.</summary>
    public string DisplayName { get; }

    /// <summary>Name of the language in that language, shown in the selector.</summary>
    public string NativeName { get; }

    public override string ToString() => NativeName;
}
