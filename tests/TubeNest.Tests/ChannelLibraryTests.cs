using System.Collections.Specialized;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class ChannelLibraryTests
{
    [Fact]
    public void Replace_raises_a_single_reset_notification()
    {
        var library = new ChannelLibrary();
        var actions = new List<NotifyCollectionChangedAction>();
        library.CollectionChanged += (_, args) => actions.Add(args.Action);

        library.Replace(new[]
        {
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"),
        });

        Assert.Equal(new[] { NotifyCollectionChangedAction.Reset }, actions);
        Assert.Equal(2, library.Count);
    }

    [Fact]
    public void Replace_discards_the_previous_contents()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Old"));

        library.Replace(new[] { TestData.CreateChannel("New") });

        Assert.Equal(new[] { "New" }, library.Select(channel => channel.Name));
    }

    [Fact]
    public void Add_still_notifies_observers()
    {
        var library = new ChannelLibrary();
        var actions = new List<NotifyCollectionChangedAction>();
        library.CollectionChanged += (_, args) => actions.Add(args.Action);

        library.Add(TestData.CreateChannel("Alpha"));

        Assert.Equal(new[] { NotifyCollectionChangedAction.Add }, actions);
    }

    [Fact]
    public void Replace_rejects_null()
    {
        var library = new ChannelLibrary();

        Assert.Throws<ArgumentNullException>(() => library.Replace(null!));
    }
}
