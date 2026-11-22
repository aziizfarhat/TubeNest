using Avalonia.Styling;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class ThemeServiceTests
{
    [Theory]
    [InlineData(AppTheme.System, "Default")]
    [InlineData(AppTheme.Light, "Light")]
    [InlineData(AppTheme.Dark, "Dark")]
    public void Theme_choices_map_to_the_expected_variant(AppTheme theme, string expectedKey)
    {
        var variant = ThemeService.ToVariant(theme);

        Assert.Equal(expectedKey, variant.Key.ToString());
    }

    [Fact]
    public void System_is_the_default_choice()
    {
        var service = new ThemeService(new RecordingThemeApplier());

        Assert.Equal(AppTheme.System, service.Current);
    }

    [Fact]
    public void Apply_forwards_the_variant_and_raises_changed()
    {
        var applier = new RecordingThemeApplier();
        var service = new ThemeService(applier);
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Apply(AppTheme.Dark);

        Assert.Equal(AppTheme.Dark, service.Current);
        Assert.Same(ThemeVariant.Dark, applier.Last);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Apply_accepts_every_defined_theme()
    {
        var applier = new RecordingThemeApplier();
        var service = new ThemeService(applier);

        service.Apply(AppTheme.Light);
        service.Apply(AppTheme.Dark);
        service.Apply(AppTheme.System);

        Assert.Equal(new[] { ThemeVariant.Light, ThemeVariant.Dark, ThemeVariant.Default }, applier.Applied);
    }

    [Fact]
    public void Apply_rejects_an_undefined_theme()
    {
        var service = new ThemeService(new RecordingThemeApplier());

        Assert.Throws<ArgumentOutOfRangeException>(() => service.Apply((AppTheme)42));
    }

    [Fact]
    public void Constructor_requires_an_applier()
    {
        Assert.Throws<ArgumentNullException>(() => new ThemeService(null!));
    }
}
