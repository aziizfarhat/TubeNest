using Avalonia.Styling;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

/// <summary>Records the variants requested by <see cref="ThemeService"/>.</summary>
internal sealed class RecordingThemeApplier : IThemeApplier
{
    public List<ThemeVariant> Applied { get; } = new();

    public ThemeVariant? Last => Applied.Count == 0 ? null : Applied[^1];

    public void ApplyVariant(ThemeVariant variant) => Applied.Add(variant);
}
