using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class SettingsStoreTests
{
    [Fact]
    public async Task Round_trips_every_setting()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(temp.Combine("settings.json"));
        var settings = new AppSettings
        {
            Language = "fr",
            Theme = AppTheme.Dark,
            AccentColor = "#1A2B3C",
            DefaultView = LibraryViewMode.List,
            CardSize = CardSize.Large,
        };

        await store.SaveAsync(settings, TestContext.Current.CancellationToken);

        var loaded = new SettingsStore(store.Path).Load();
        Assert.Equal(settings, loaded);
    }

    [Fact]
    public void Missing_file_returns_defaults()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(temp.Combine("settings.json"));

        var loaded = store.Load();

        Assert.Equal(new AppSettings(), loaded);
    }

    [Fact]
    public void Invalid_json_returns_defaults_and_keeps_a_backup()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, "{ broken");
        var store = new SettingsStore(path);

        var loaded = store.Load();

        Assert.Equal(new AppSettings(), loaded);
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
    }

    [Fact]
    public void Newer_schema_is_backed_up_and_defaults_are_returned()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, """{ "schemaVersion": 99, "language": "fr", "theme": "Dark" }""");
        var store = new SettingsStore(path);

        var loaded = store.Load();

        Assert.Equal(new AppSettings(), loaded);
        var backup = Directory.GetFiles(temp.Path, "*.newer-schema-*.bak");
        Assert.Single(backup);
        Assert.Contains("\"language\": \"fr\"", File.ReadAllText(backup[0]), StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_version_zero_is_treated_as_the_current_version()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, """{ "schemaVersion": 0, "language": "fr", "theme": "Dark" }""");

        var loaded = new SettingsStore(path).Load();

        Assert.Equal("fr", loaded.Language);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
    }

    [Fact]
    public void Each_invalid_field_falls_back_independently()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "language": "   ",
              "theme": "neon",
              "accentColor": "red",
              "defaultView": "tiles",
              "cardSize": "enormous"
            }
            """);

        var loaded = new SettingsStore(path).Load();

        Assert.Equal(AppSettings.DefaultLanguage, loaded.Language);
        Assert.Equal(AppTheme.System, loaded.Theme);
        Assert.Null(loaded.AccentColor);
        Assert.Equal(LibraryViewMode.Grid, loaded.DefaultView);
        Assert.Equal(CardSize.Medium, loaded.CardSize);
    }

    [Theory]
    [InlineData("#aabbcc", "#AABBCC")]
    [InlineData("#123456", "#123456")]
    [InlineData("#12345", null)]
    [InlineData("123456", null)]
    [InlineData("#GGGGGG", null)]
    public void Accent_color_is_validated_and_normalized(string stored, string? expected)
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, $$"""{ "schemaVersion": 1, "accentColor": "{{stored}}" }""");

        var loaded = new SettingsStore(path).Load();

        Assert.Equal(expected, loaded.AccentColor);
    }

    [Fact]
    public async Task The_file_carries_a_schema_version_and_no_api_key()
    {
        using var temp = new TempDirectory();
        var store = new SettingsStore(temp.Combine("settings.json"));

        await store.SaveAsync(new AppSettings { Language = "fr" }, TestContext.Current.CancellationToken);

        var json = await File.ReadAllTextAsync(store.Path, TestContext.Current.CancellationToken);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.DoesNotContain("apiKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("youtube", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unknown_properties_are_ignored()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, """{ "schemaVersion": 1, "language": "fr", "futureSetting": true }""");

        var loaded = new SettingsStore(path).Load();

        Assert.Equal("fr", loaded.Language);
    }
}
