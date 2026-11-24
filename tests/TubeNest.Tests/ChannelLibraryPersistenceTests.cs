using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelLibraryPersistenceTests
{
    [Fact]
    public async Task Activating_does_not_save_the_library_that_was_already_loaded()
    {
        var store = new FakeChannelStore();
        var library = TestData.CreateLibrary(TestData.CreateChannel("Alpha"));
        using var persistence = new ChannelLibraryPersistence(library, store);

        persistence.Activate();
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task Adding_a_channel_saves_a_snapshot()
    {
        var store = new FakeChannelStore();
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Add(TestData.CreateChannel("Alpha"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal("Alpha", Assert.Single(saved).Name);
    }

    [Fact]
    public async Task Removing_a_channel_saves_the_new_set()
    {
        var alpha = TestData.CreateChannel("Alpha");
        var library = TestData.CreateLibrary(alpha, TestData.CreateChannel("Beta"));
        var store = new FakeChannelStore();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Remove(alpha);
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal("Beta", Assert.Single(saved).Name);
    }

    [Fact]
    public async Task Replacing_the_library_saves_the_replacement()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Alpha"));
        var store = new FakeChannelStore();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Replace(new[] { TestData.CreateChannel("Beta"), TestData.CreateChannel("Gamma") });
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal(new[] { "Beta", "Gamma" }, saved.Select(channel => channel.Name));
    }

    [Fact]
    public async Task Rapid_changes_are_written_in_order_with_the_latest_library_last()
    {
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.Delay(10),
        };
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Add(TestData.CreateChannel("Alpha"));
        library.Add(TestData.CreateChannel("Beta"));
        library.Add(TestData.CreateChannel("Gamma"));

        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, store.Saved.Count);
        Assert.Equal(
            new[] { 1, 2, 3 },
            store.Saved.Select(snapshot => snapshot.Count));
        Assert.Equal("Gamma", store.Saved[^1][^1].Name);
    }

    [Fact]
    public async Task Disposing_stops_new_writes_but_pending_ones_still_complete()
    {
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.Delay(20),
        };
        var library = TestData.CreateLibrary();
        var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Add(TestData.CreateChannel("Alpha"));
        persistence.Dispose();
        library.Add(TestData.CreateChannel("Beta"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal("Alpha", Assert.Single(saved).Name);
    }

    [Fact]
    public async Task A_failed_write_is_captured()
    {
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.FromException(new UnauthorizedAccessException("read-only")),
        };
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        library.Add(TestData.CreateChannel("Alpha"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.IsType<UnauthorizedAccessException>(persistence.LastError);
    }

    [Fact]
    public async Task Activating_twice_still_saves_once_per_change()
    {
        var store = new FakeChannelStore();
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);

        persistence.Activate();
        persistence.Activate();
        library.Add(TestData.CreateChannel("Alpha"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, store.SaveCount);
    }
}
