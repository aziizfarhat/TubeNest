using TubeNest.Services.Themes;

namespace TubeNest.Tests;

/// <summary>Records accent palettes instead of touching Avalonia application resources.</summary>
internal sealed class RecordingAccentApplier : IAccentApplier
{
    public List<AccentPalette> Applied { get; } = new();

    public int Resets { get; private set; }

    public AccentPalette? Last => Applied.Count == 0 ? null : Applied[^1];

    public void Apply(AccentPalette palette) => Applied.Add(palette);

    public void Reset() => Resets++;
}
