namespace TubeNest.Services.Themes;

/// <summary>
/// Publishes an accent palette to the UI. Abstracted so the accent service can be tested
/// without an <see cref="Avalonia.Application"/> instance.
/// </summary>
public interface IAccentApplier
{
    /// <summary>Replaces the accent tokens with the values derived from the user's color.</summary>
    void Apply(AccentPalette palette);

    /// <summary>Removes the override so the theme's built-in accent is used again.</summary>
    void Reset();
}
