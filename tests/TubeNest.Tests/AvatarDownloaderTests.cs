using System.Net;
using System.Net.Http;
using TubeNest.Services.Channels;

#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Tests the remote avatar cache: HTTPS enforcement, magic-byte validation, size limit,
/// timeout, safe filenames and reuse of an already downloaded file. All HTTP is mocked.
/// </summary>
public class AvatarDownloaderTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Task.FromResult(_respond(request));
        }
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
    };

    private static RemoteAvatarDownloader Create(
        AvatarCache cache,
        HttpMessageHandler handler,
        TimeSpan? timeout = null)
    {
        var client = new HttpClient(handler);
        return new RemoteAvatarDownloader(cache, () => client, timeout ?? TimeSpan.FromSeconds(5));
    }

    private static HttpResponseMessage ImageResponse(byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    [Fact]
    public async Task Downloads_a_png_and_returns_a_safe_relative_path()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => ImageResponse(PngBytes));
        var downloader = Create(cache, handler);

        var result = await downloader.DownloadAsync("https://yt3.ggpht.com/avatar.png");

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.RelativePath);
        Assert.StartsWith("avatars/remote-", result.RelativePath!);
        Assert.EndsWith(".png", result.RelativePath!);
        Assert.DoesNotContain("..", result.RelativePath!);
        Assert.NotNull(cache.Resolve(result.RelativePath));
        Assert.True(File.Exists(cache.Resolve(result.RelativePath)!));
    }

    [Fact]
    public async Task Reuses_the_cached_file_without_a_second_request()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => ImageResponse(PngBytes));
        var downloader = Create(cache, handler);

        var first = await downloader.DownloadAsync("https://yt3.ggpht.com/same.png");
        var second = await downloader.DownloadAsync("https://yt3.ggpht.com/same.png");

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.RelativePath, second.RelativePath);
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task Different_urls_are_cached_separately()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => ImageResponse(PngBytes));
        var downloader = Create(cache, handler);

        var first = await downloader.DownloadAsync("https://yt3.ggpht.com/one.png");
        var second = await downloader.DownloadAsync("https://yt3.ggpht.com/two.png");

        Assert.NotEqual(first.RelativePath, second.RelativePath);
        Assert.Equal(2, handler.Requests);
    }

    [Fact]
    public async Task Refuses_plain_http_urls()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => ImageResponse(PngBytes));
        var downloader = Create(cache, handler);

        var result = await downloader.DownloadAsync("http://example.com/avatar.png");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.NotHttps, result.Error);
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public async Task Rejects_a_non_image_body()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>not an image</html>"),
        });
        var downloader = Create(cache, handler);

        var result = await downloader.DownloadAsync("https://example.com/avatar.jpg");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.NotAnImage, result.Error);
    }

    [Fact]
    public async Task Rejects_a_body_larger_than_the_limit()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ =>
        {
            var response = ImageResponse(PngBytes);
            // Advertise an oversized length so the downloader can stop before reading it all.
            response.Content.Headers.ContentLength = AvatarCache.MaxBytes + 1;
            return response;
        });
        var downloader = Create(cache, handler);

        var result = await downloader.DownloadAsync("https://example.com/huge.png");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.TooLarge, result.Error);
    }

    [Fact]
    public async Task Reports_download_failure_for_an_error_status()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var downloader = Create(cache, handler);

        var result = await downloader.DownloadAsync("https://example.com/missing.png");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.DownloadFailed, result.Error);
    }

    [Fact]
    public async Task Reports_timeout_when_the_server_hangs()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var downloader = Create(cache, new HangingHandler(), TimeSpan.FromMilliseconds(200));

        var result = await downloader.DownloadAsync("https://example.com/slow.png");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.Timeout, result.Error);
    }

    [Fact]
    public async Task Reports_invalid_url()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);
        var downloader = Create(cache, new StubHandler(_ => ImageResponse(PngBytes)));

        var result = await downloader.DownloadAsync("not a url");

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarDownloadError.InvalidUrl, result.Error);
    }
}
