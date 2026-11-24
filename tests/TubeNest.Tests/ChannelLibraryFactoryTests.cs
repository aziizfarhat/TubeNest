using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelLibraryFactoryTests
{
    [Fact]
    public void Stored_channels_take_precedence_over_sample_data()
    {
        var stored = new[]
        {
            TestData.CreateChannel("Stored", BuiltInCategories.ScienceId),
        };
        var store = new FakeChannelStore { LoadResult = stored };

        var library = ChannelLibraryFactory.Create(store, useSeedData: true);

        Assert.Equal("Stored", Assert.Single(library).Name);
    }

    [Fact]
    public void An_existing_empty_library_is_respected()
    {
        var store = new FakeChannelStore { LoadResult = Array.Empty<Channel>() };

        var library = ChannelLibraryFactory.Create(store, useSeedData: true);

        Assert.Empty(library);
    }

    [Fact]
    public void An_unreadable_or_missing_file_produces_an_empty_library_without_sample_data()
    {
        var store = new FakeChannelStore { LoadResult = null };

        var library = ChannelLibraryFactory.Create(store, useSeedData: false);

        Assert.Empty(library);
    }

    [Fact]
    public void Creating_the_library_never_writes_to_the_store()
    {
        var store = new FakeChannelStore { LoadResult = null };

        _ = ChannelLibraryFactory.Create(store, useSeedData: true);

        Assert.Equal(0, store.SaveCount);
    }

#if DEBUG
    [Fact]
    public void Debug_builds_fall_back_to_the_sample_library_when_no_file_exists()
    {
        var store = new FakeChannelStore { LoadResult = null };

        var library = ChannelLibraryFactory.Create(store, useSeedData: true);

        Assert.Equal(16, library.Count);
        Assert.Equal(0, store.SaveCount);
    }
#endif
}
