using System.Text.Json;
using TubeNest.Persistence;

namespace TubeNest.Tests;

public class JsonFileStoreTests
{
    private sealed class Payload
    {
        public int SchemaVersion { get; set; } = 1;

        public string? Value { get; set; }
    }

    private static JsonFileStore<Payload> CreateStore(TempDirectory temp, out string path)
    {
        path = temp.Combine("document.json");
        return new JsonFileStore<Payload>(path);
    }

    [Fact]
    public async Task Save_creates_the_file_and_leaves_no_temporary_file()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);

        await store.SaveAsync(new Payload { Value = "hello" }, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(path));
        var reloaded = store.Load();
        Assert.Equal("hello", reloaded?.Value);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp-*"));
    }

    [Fact]
    public async Task Save_replaces_existing_content_instead_of_appending()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);

        await store.SaveAsync(new Payload { Value = "first" }, TestContext.Current.CancellationToken);
        await store.SaveAsync(new Payload { Value = "second" }, TestContext.Current.CancellationToken);

        var text = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        Assert.Contains("second", text, StringComparison.Ordinal);
        Assert.DoesNotContain("first", text, StringComparison.Ordinal);
        Assert.Equal("second", store.Load()?.Value);
    }

    [Fact]
    public void Load_returns_null_when_the_file_does_not_exist()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out _);

        Assert.Null(store.Load());
    }

    [Fact]
    public void Load_backs_up_invalid_json_and_returns_null()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);
        File.WriteAllText(path, "{ this is not json");

        Assert.Null(store.Load());

        var backups = Directory.GetFiles(temp.Path, "*.invalid-json-*.bak");
        Assert.Single(backups);
        Assert.Equal("{ this is not json", File.ReadAllText(backups[0]));
    }

    [Fact]
    public void Load_backs_up_an_empty_file_and_returns_null()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);
        File.WriteAllText(path, "   ");

        Assert.Null(store.Load());

        Assert.Single(Directory.GetFiles(temp.Path, "*.empty-*.bak"));
    }

    [Fact]
    public async Task Concurrent_saves_from_one_store_leave_a_parseable_file()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);

        await Task.WhenAll(Enumerable.Range(0, 25)
            .Select(index => Task.Run(() => store.SaveAsync(
                new Payload { Value = $"value-{index}" },
                TestContext.Current.CancellationToken))));

        var json = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        var parsed = JsonSerializer.Deserialize<Payload>(json, PersistenceJson.Default);

        Assert.NotNull(parsed);
        Assert.StartsWith("value-", parsed!.Value, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp-*"));
    }

    [Fact]
    public async Task Concurrent_saves_from_two_instances_of_the_same_path_are_serialized()
    {
        using var temp = new TempDirectory();
        var first = CreateStore(temp, out var path);
        var second = new JsonFileStore<Payload>(path);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(async () =>
        {
            var store = index % 2 == 0 ? first : second;
            await store.SaveAsync(new Payload { Value = $"value-{index}" }, TestContext.Current.CancellationToken);
        })));

        var parsed = first.Load();
        Assert.NotNull(parsed);
        Assert.StartsWith("value-", parsed!.Value, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp-*"));
    }

    [Fact]
    public async Task Saving_creates_missing_directories()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("nested", "deeper", "document.json");
        var store = new JsonFileStore<Payload>(path);

        await store.SaveAsync(new Payload { Value = "nested" }, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(path));
        Assert.Equal("nested", store.Load()?.Value);
    }

    [Fact]
    public async Task Written_json_is_utf8_without_a_byte_order_mark()
    {
        using var temp = new TempDirectory();
        var store = CreateStore(temp, out var path);

        await store.SaveAsync(new Payload { Value = "é" }, TestContext.Current.CancellationToken);

        var bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.Contains("é", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }
}
