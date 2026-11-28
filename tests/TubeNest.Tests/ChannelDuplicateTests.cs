using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

/// <summary>
/// Regression coverage for the duplicate bug reported after manual testing: every common way of
/// pasting the same channel must be accepted by the parser and detected as a duplicate, and the
/// result must name the existing channel instead of reporting an unrelated URL error.
/// </summary>
public class ChannelDuplicateTests
{
    private const string Handle = "DeepField";
    private const string ChannelId = "UCabcdefghijklmnopqrstuv";

    private sealed class Context : IDisposable
    {
        public Context(Channel existing)
        {
            Library = TestData.CreateLibrary(existing);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Temp = new TempDirectory();
            Manager = new ChannelManager(
                Library,
                TestData.CreateCatalog(),
                Persistence,
                new AvatarCache(Temp.Path));
        }

        public TempDirectory Temp { get; }

        public ChannelLibrary Library { get; }

        public FakeChannelStore Store { get; } = new();

        public ChannelLibraryPersistence Persistence { get; }

        public ChannelManager Manager { get; }

        public void Dispose()
        {
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static Channel ExistingHandleChannel()
    {
        var channel = TestData.CreateChannel("Deep Field", handle: "@" + Handle);
        channel.Url = "https://www.youtube.com/@" + Handle;
        return channel;
    }

    private static Channel ExistingChannelIdChannel()
    {
        var channel = TestData.CreateChannel("Deep Field");
        channel.ChannelId = ChannelId;
        channel.Url = "https://www.youtube.com/channel/" + ChannelId;
        return channel;
    }

    [Theory]
    [InlineData("https://www.youtube.com/@DeepField")]
    [InlineData("https://www.youtube.com/@deepfield")]
    [InlineData("http://www.youtube.com/@DeepField")]
    [InlineData("https://youtube.com/@DeepField")]
    [InlineData("http://youtube.com/@DeepField")]
    [InlineData("https://m.youtube.com/@DeepField")]
    [InlineData("https://www.youtube.com/@DeepField/")]
    [InlineData("https://www.youtube.com/@DeepField?si=tracking")]
    [InlineData("https://www.youtube.com/@DeepField/?si=tracking")]
    [InlineData("https://www.youtube.com/@DeepField/videos")]
    [InlineData("https://www.youtube.com/@DeepField/featured")]
    [InlineData("https://www.youtube.com/@DeepField/about")]
    [InlineData("https://www.youtube.com/@DeepField/streams")]
    [InlineData("https://www.youtube.com/@DeepField/playlists")]
    [InlineData("https://www.youtube.com/@DeepField/shorts")]
    [InlineData("youtube.com/@DeepField")]
    [InlineData("www.youtube.com/@DeepField")]
    [InlineData("m.youtube.com/@DeepField")]
    [InlineData("  https://www.youtube.com/@DeepField/videos?view=0  ")]
    public async Task Handle_url_variants_are_accepted_and_are_duplicates(string url)
    {
        using var context = new Context(ExistingHandleChannel());

        var parsed = YouTubeUrlParser.Parse(url);
        Assert.True(parsed.IsSuccess, $"{url} was refused with {parsed.Error}");

        var result = await context.Manager.CreateAsync(
            new ChannelDraft { Name = "Again", Url = url },
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.Duplicate, result.Error);
        Assert.Equal("Deep Field", result.ExistingChannelName);
        Assert.Single(context.Library);
    }

    [Theory]
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmnopqrstuv")]
    [InlineData("http://youtube.com/channel/UCabcdefghijklmnopqrstuv")]
    [InlineData("https://m.youtube.com/channel/UCabcdefghijklmnopqrstuv/")]
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmnopqrstuv/videos")]
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmnopqrstuv?si=tracking")]
    [InlineData("youtube.com/channel/UCabcdefghijklmnopqrstuv")]
    public async Task Channel_id_url_variants_are_accepted_and_are_duplicates(string url)
    {
        using var context = new Context(ExistingChannelIdChannel());

        var parsed = YouTubeUrlParser.Parse(url);
        Assert.True(parsed.IsSuccess, $"{url} was refused with {parsed.Error}");

        var result = await context.Manager.CreateAsync(
            new ChannelDraft { Name = "Again", Url = url },
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.Duplicate, result.Error);
        Assert.Equal("Deep Field", result.ExistingChannelName);
        Assert.Single(context.Library);
    }

    [Theory]
    [InlineData("https://www.youtube.com/@DeepField")]
    [InlineData("https://www.youtube.com/@DeepField/videos")]
    public async Task Handle_case_differences_never_create_duplicates(string secondUrl)
    {
        using var context = new Context(ExistingHandleChannel());

        var result = await context.Manager.CreateAsync(
            new ChannelDraft { Name = "Again", Url = secondUrl },
            TestContext.Current.CancellationToken);

        Assert.Equal(ChannelValidationError.Duplicate, result.Error);
        Assert.Single(context.Library);
    }
}
