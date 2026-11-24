using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Tests;

public class SecretsStoreTests
{
    [Fact]
    public async Task Round_trips_the_api_key_in_its_own_file()
    {
        using var temp = new TempDirectory();
        var store = new SecretsStore(temp.Combine("secrets.json"));

        await store.SaveAsync(new AppSecrets { YoutubeApiKey = "AIza-test-key" }, TestContext.Current.CancellationToken);

        var loaded = new SecretsStore(store.Path).Load();
        Assert.Equal("AIza-test-key", loaded.YoutubeApiKey);
        Assert.EndsWith("secrets.json", store.Path, StringComparison.Ordinal);

        var json = await File.ReadAllTextAsync(store.Path, TestContext.Current.CancellationToken);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_file_returns_empty_secrets()
    {
        using var temp = new TempDirectory();
        var store = new SecretsStore(temp.Combine("secrets.json"));

        Assert.Null(store.Load().YoutubeApiKey);
    }

    [Fact]
    public void Invalid_json_returns_empty_secrets_and_keeps_a_backup()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("secrets.json");
        File.WriteAllText(path, "{");
        var store = new SecretsStore(path);

        Assert.Null(store.Load().YoutubeApiKey);
        Assert.Single(Directory.GetFiles(temp.Path, "*.invalid-json-*.bak"));
    }

    [Fact]
    public void A_newer_schema_is_backed_up_and_ignored()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("secrets.json");
        File.WriteAllText(path, """{ "schemaVersion": 5, "youtubeApiKey": "future" }""");
        var store = new SecretsStore(path);

        Assert.Null(store.Load().YoutubeApiKey);
        Assert.Single(Directory.GetFiles(temp.Path, "*.newer-schema-*.bak"));
    }

    [Fact]
    public async Task Blank_keys_are_stored_as_null()
    {
        using var temp = new TempDirectory();
        var store = new SecretsStore(temp.Combine("secrets.json"));

        await store.SaveAsync(new AppSecrets { YoutubeApiKey = "   " }, TestContext.Current.CancellationToken);

        Assert.Null(store.Load().YoutubeApiKey);
    }
}
