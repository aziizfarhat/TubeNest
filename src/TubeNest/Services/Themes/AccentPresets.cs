namespace TubeNest.Services.Themes;

/// <summary>An accent color offered in the settings dialog.</summary>
/// <param name="Hex">Canonical <c>#RRGGBB</c> value.</param>
/// <param name="NameKey">Localization key for the tooltip and accessible name.</param>
public sealed record AccentPreset(string Hex, string NameKey);

/// <summary>
/// The curated accent palette. Colors live here rather than in <c>Tokens.axaml</c> because the
/// user's choice is data, not a theme token; the applied token values are derived at runtime.
/// </summary>
public static class AccentPresetCatalog
{
    /// <summary>Presets shown as swatches, in display order.</summary>
    public static IReadOnlyList<AccentPreset> All { get; } = new[]
    {
        new AccentPreset("#6C5CE7", "Accent.Violet"),
        new AccentPreset("#2563EB", "Accent.Blue"),
        new AccentPreset("#0D9488", "Accent.Teal"),
        new AccentPreset("#16A34A", "Accent.Green"),
        new AccentPreset("#D97706", "Accent.Amber"),
        new AccentPreset("#E11D48", "Accent.Raspberry"),
        new AccentPreset("#DB2777", "Accent.Pink"),
        new AccentPreset("#475569", "Accent.Slate"),
    };
}
