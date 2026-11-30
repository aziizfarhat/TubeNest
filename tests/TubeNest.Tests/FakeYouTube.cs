using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

/// <summary>In-memory secrets store so settings tests never touch the user's profile.</summary>
internal sealed class InMemorySecretsStore : ISecretsStore
{
    private AppSecrets _secrets;

    public InMemorySecretsStore(string? apiKey = null)
    {
        _secrets = new AppSecrets { YoutubeApiKey = apiKey };
    }

    public int SaveCount { get; private set; }

    public AppSecrets Load() => _secrets;

    public Task SaveAsync(AppSecrets secrets, CancellationToken cancellationToken = default)
    {
        _secrets = secrets;
        SaveCount++;
        return Task.CompletedTask;
    }
}

/// <summary>
/// Deterministic YouTube service for view-model tests. Resolves to a configured metadata
/// object or throws a chosen failure; never touches the network.
/// </summary>
internal sealed class FakeYouTubeService : IYouTubeService
{
    private readonly Func<string, ChannelMetadata> _resolve;
    private readonly Exception? _testFailure;

    public FakeYouTubeService(
        Func<string, ChannelMetadata>? resolve = null,
        Exception? testFailure = null,
        bool isConfigured = true)
    {
        _resolve = resolve ?? (_ => new ChannelMetadata { ChannelId = "UCfake", Name = "Fake" });
        _testFailure = testFailure;
        IsConfigured = isConfigured;
    }

    public bool IsConfigured { get; set; }

    public int ResolveCount { get; private set; }

    public int TestCount { get; private set; }

    public string? LastTestedKey { get; private set; }

    public string? LastUrl { get; private set; }

    public Task<ChannelMetadata> ResolveChannelAsync(string channelUrl, CancellationToken cancellationToken = default)
    {
        ResolveCount++;
        LastUrl = channelUrl;
        return Task.FromResult(_resolve(channelUrl));
    }

    public Task<bool> TestConnectionAsync(string? apiKey = null, CancellationToken cancellationToken = default)
    {
        TestCount++;
        LastTestedKey = apiKey;
        return _testFailure is null ? Task.FromResult(true) : Task.FromException<bool>(_testFailure);
    }
}

/// <summary>Deterministic avatar downloader: records URLs and returns a fixed result.</summary>
internal sealed class FakeAvatarDownloader : IAvatarDownloader
{
    public AvatarDownloadResult Result { get; set; } =
        AvatarDownloadResult.Success("avatars/remote-test.png");

    public int DownloadCount { get; private set; }

    public string? LastUrl { get; private set; }

    public Task<AvatarDownloadResult> DownloadAsync(string? remoteUrl, CancellationToken cancellationToken = default)
    {
        DownloadCount++;
        LastUrl = remoteUrl;
        return Task.FromResult(Result);
    }
}
