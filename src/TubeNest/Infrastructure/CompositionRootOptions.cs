namespace TubeNest.Infrastructure;

/// <summary>Overrides used by tests and by tools that must avoid the real user profile.</summary>
public sealed class CompositionRootOptions
{
    /// <summary>
    /// Absolute data folder. When <c>null</c>, the cross-platform per-user folder for the
    /// current build flavour is used (development builds get their own folder).
    /// </summary>
    public string? DataDirectory { get; init; }

    /// <summary>
    /// Overrides development sample data for Debug builds. Defaults to
    /// <see cref="CompositionRoot.UsesDevelopmentSeed"/>.
    /// </summary>
    public bool? UseDevelopmentSeedData { get; init; }
}
