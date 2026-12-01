using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class AccentServiceTests
{
    [Fact]
    public void Apply_normalizes_and_forwards_the_derived_palette()
    {
        var applier = new RecordingAccentApplier();
        var service = new AccentService(applier);
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Apply("#2563eb");

        Assert.Equal("#2563EB", service.Current);
        Assert.Single(applier.Applied);
        Assert.Equal("#2563EB", AccentColorParser.ToHex(applier.Last!.Accent));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Applying_the_same_accent_twice_is_ignored()
    {
        var applier = new RecordingAccentApplier();
        var service = new AccentService(applier);
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Apply("#2563EB");
        service.Apply("#2563eb");

        Assert.Single(applier.Applied);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Reset_restores_the_theme_default_once()
    {
        var applier = new RecordingAccentApplier();
        var service = new AccentService(applier);
        service.Apply("#2563EB");
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Apply(null);
        service.Apply(null);

        Assert.Null(service.Current);
        Assert.Equal(1, applier.Resets);
        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("")]
    public void Invalid_values_are_rejected_without_touching_the_applier(string value)
    {
        var applier = new RecordingAccentApplier();
        var service = new AccentService(applier);

        Assert.Throws<ArgumentException>(() => service.Apply(value));
        Assert.Empty(applier.Applied);
        Assert.Null(service.Current);
    }

    [Fact]
    public void Constructor_requires_an_applier()
    {
        Assert.Throws<ArgumentNullException>(() => new AccentService(null!));
    }
}