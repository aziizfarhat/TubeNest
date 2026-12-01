namespace TubeNest.Services.Themes;

/// <summary>Controls the accent color used by selection, actions and indicators.</summary>
public interface IAccentService
{
    /// <summary>
    /// The active accent as canonical <c>#RRGGBB</c>, or <c>null</c> when the theme default
    /// (violet) is in use.
    /// </summary>
    string? Current { get; }

    /// <summary>
    /// Applies <paramref name="accentHex"/> immediately, or restores the theme default when it
    /// is <c>null</c>. Throws <see cref="ArgumentException"/> for a malformed value.
    /// </summary>
    void Apply(string? accentHex);

    /// <summary>Raised after the effective accent changed.</summary>
    event EventHandler? Changed;
}
