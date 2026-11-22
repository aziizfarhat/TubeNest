namespace TubeNest.Services.Localization;

/// <summary>
/// Metadata describing an available UI language.
/// </summary>
/// <param name="Code">Stable language code (for example <c>en</c> or <c>fr</c>).</param>
/// <param name="DisplayName">English name of the language.</param>
/// <param name="NativeName">Name of the language in that language.</param>
public sealed record LanguageInfo(string Code, string DisplayName, string NativeName);
