using TubeNest.Persistence;

namespace TubeNest.Tests;

/// <summary>
/// Schema 1 stored the same fields but could contain duplicate or negative custom ranks. Loading
/// repairs them without writing, and the next save stores the version 2 shape.
/// </summary>
public class ChannelRankMigrationTests
{
    private static void WriteVersionOne(string path, string channels)
    {
        File.WriteAllText(path, $$"""
            {
              "schemaVersion": 1,
              "channels": [
                {{channels}}
              ]
            }
            """);
    }

    private static string Channel(string id, string name, int rank) => $$"""
        { "id": "00000000-0000-0000-0000-{{id}}", "name": "{{name}}", "url": "https://www.youtube.com/@{{name.ToLowerInvariant()}}", "sortOrder": {{rank}} }
        """;

    [Fact]
    public void Duplicate_ranks_in_a_version_one_file_are_normalized_on_load()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        WriteVersionOne(
            path,
            string.Join(",", Channel("000000000001", "Alpha", 0), Channel("000000000002", "Bravo", 0), Channel("000000000003", "Charlie", 0)));

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie" }, loaded!.Select(channel => channel.DisplayName));
        Assert.Equal(new[] { 0, 1, 2 }, loaded.Select(channel => channel.SortOrder));
    }

    [Fact]
    public void Negative_ranks_in_a_version_one_file_are_normalized_on_load()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        WriteVersionOne(
            path,
            string.Join(",", Channel("000000000001", "Bravo", -1), Channel("000000000002", "Alpha", -3), Channel("000000000003", "Charlie", -2)));

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        var ordered = loaded!.OrderBy(channel => channel.SortOrder).ToArray();
        Assert.Equal(new[] { "Alpha", "Charlie", "Bravo" }, ordered.Select(channel => channel.DisplayName));
        Assert.Equal(new[] { 0, 1, 2 }, ordered.Select(channel => channel.SortOrder));
    }

    [Fact]
    public void Distinct_ranks_and_gaps_are_preserved_when_loading()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        WriteVersionOne(
            path,
            string.Join(",", Channel("000000000001", "Alpha", 0), Channel("000000000002", "Beta", 5), Channel("000000000003", "Gamma", 10)));

        var loaded = new ChannelStore(path).Load();

        Assert.NotNull(loaded);
        Assert.Equal(new[] { 0, 5, 10 }, loaded!.Select(channel => channel.SortOrder));
    }

    [Fact]
    public async Task The_next_save_after_a_version_one_load_writes_schema_two()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        WriteVersionOne(
            path,
            string.Join(",", Channel("000000000001", "Alpha", 0), Channel("000000000002", "Bravo", 0)));
        var store = new ChannelStore(path);
        var loaded = store.Load();
        Assert.NotNull(loaded);

        await store.SaveAsync(loaded!, TestContext.Current.CancellationToken);

        var json = File.ReadAllText(path);
        Assert.Contains("\"schemaVersion\": 2", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"schemaVersion\": 1", json, StringComparison.Ordinal);

        var reloaded = new ChannelStore(path).Load();
        Assert.NotNull(reloaded);
        Assert.Equal(new[] { 0, 1 }, reloaded!.Select(channel => channel.SortOrder));
    }
}
