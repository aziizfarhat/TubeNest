namespace TubeNest.Services.Localization;

/// <summary>Direction in which a language is written and its interface is laid out.</summary>
public enum LanguageDirection
{
    /// <summary>Left-to-right, such as English, French or Russian.</summary>
    LeftToRight,

    /// <summary>Right-to-left, such as Arabic or Hebrew.</summary>
    RightToLeft,
}

/// <summary>
/// Metadata describing an available UI language. The registry supplies direction, plural rule
/// and font hint defaults, so a catalog only has to declare its code and names.
/// </summary>
/// <param name="Code">Stable BCP-47 language code (for example <c>en</c>, <c>fr</c> or <c>ar</c>).</param>
/// <param name="DisplayName">English name of the language.</param>
/// <param name="NativeName">Name of the language in that language.</param>
/// <param name="Direction">Writing direction, or <c>null</c> to use the registry default.</param>
/// <param name="PluralRule">CLDR plural rule id, or <c>null</c> to use the registry default.</param>
/// <param name="FontFallbackHint">Optional preferred fallback family for this script.</param>
public sealed class LanguageInfo
{
    public LanguageInfo(
        string code,
        string displayName,
        string nativeName,
        LanguageDirection? direction = null,
        string? pluralRule = null,
        string? fontFallbackHint = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(nativeName);

        Code = code.Trim();
        DisplayName = displayName.Trim();
        NativeName = nativeName.Trim();
        Direction = direction ?? LanguageRegistry.DirectionFor(Code);
        PluralRule = string.IsNullOrWhiteSpace(pluralRule)
            ? LanguageRegistry.PluralRuleFor(Code)
            : pluralRule.Trim();
        FontFallbackHint = string.IsNullOrWhiteSpace(fontFallbackHint)
            ? LanguageRegistry.FontFallbackFor(Code)
            : fontFallbackHint.Trim();
    }

    /// <summary>Stable language code, for example <c>en</c> or <c>fr-CA</c>.</summary>
    public string Code { get; }

    /// <summary>English name of the language.</summary>
    public string DisplayName { get; }

    /// <summary>Name of the language in that language, shown in the selector.</summary>
    public string NativeName { get; }

    /// <summary>Writing direction of the language.</summary>
    public LanguageDirection Direction { get; }

    /// <summary>CLDR plural rule id used for counted strings.</summary>
    public string PluralRule { get; }

    /// <summary>Optional font family hint for scripts that need a specific fallback.</summary>
    public string? FontFallbackHint { get; }

    /// <summary>True when the language is written right-to-left.</summary>
    public bool IsRightToLeft => Direction == LanguageDirection.RightToLeft;

    public override string ToString() => Code;
}
