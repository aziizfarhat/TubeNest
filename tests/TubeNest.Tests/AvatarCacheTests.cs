using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class AvatarCacheTests
{
    private static void WriteImage(string path, params byte[] bytes) => File.WriteAllBytes(path, bytes);

    private static byte[] Png() =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };

    private static byte[] Jpeg() => new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0 };

    private static byte[] Gif() => new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0, 0 };

    private static byte[] Bmp() => new byte[] { (byte)'B', (byte)'M', 0, 0, 0, 0, 0, 0 };

    private static byte[] Webp() => new byte[]
    {
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0,
        (byte)'W', (byte)'E', (byte)'B', (byte)'P',
    };

    [Fact]
    public async Task A_png_is_copied_under_a_generated_name()
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("My holiday photo.png");
        WriteImage(source, Png());

        var cache = new AvatarCache(temp.Path);
        var result = await cache.ImportAsync(source, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(AvatarImportError.None, result.Error);
        Assert.StartsWith("avatars/", result.RelativePath, StringComparison.Ordinal);
        Assert.EndsWith(".png", result.RelativePath, StringComparison.Ordinal);
        Assert.DoesNotContain("holiday", result.RelativePath, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(
            "^[0-9a-f]{32}\\.png$",
            Path.GetFileName(result.RelativePath!.Replace('/', Path.DirectorySeparatorChar)));

        var absolute = cache.Resolve(result.RelativePath);
        Assert.NotNull(absolute);
        Assert.True(File.Exists(absolute));
        Assert.StartsWith(Path.Combine(temp.Path, "avatars"), absolute, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".gif")]
    [InlineData(".bmp")]
    [InlineData(".webp")]
    public async Task The_extension_comes_from_the_detected_magic_bytes(string expectedExtension)
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("image.bin");
        var bytes = expectedExtension switch
        {
            ".jpg" => Jpeg(),
            ".gif" => Gif(),
            ".bmp" => Bmp(),
            ".webp" => Webp(),
            _ => throw new ArgumentOutOfRangeException(nameof(expectedExtension)),
        };
        WriteImage(source, bytes);

        var cache = new AvatarCache(temp.Path);
        var result = await cache.ImportAsync(source, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.EndsWith(expectedExtension, result.RelativePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_whose_bytes_are_not_an_image_is_refused()
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("fake.png");
        File.WriteAllText(source, "this is not an image");

        var cache = new AvatarCache(temp.Path);
        var result = await cache.ImportAsync(source, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarImportError.NotAnImage, result.Error);
        Assert.Null(result.RelativePath);
        Assert.False(Directory.Exists(cache.AvatarDirectory));
    }

    [Fact]
    public async Task A_missing_source_is_refused()
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);

        var result = await cache.ImportAsync(temp.Combine("missing.png"), TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarImportError.SourceMissing, result.Error);
    }

    [Fact]
    public async Task An_image_larger_than_the_limit_is_refused()
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("huge.png");
        var bytes = new byte[AvatarCache.MaxBytes + 1];
        Png().CopyTo(bytes, 0);
        File.WriteAllBytes(source, bytes);

        var cache = new AvatarCache(temp.Path);
        var result = await cache.ImportAsync(source, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(AvatarImportError.TooLarge, result.Error);
        Assert.False(Directory.Exists(cache.AvatarDirectory));
    }

    [Theory]
    [InlineData("avatars/../../channels.json")]
    [InlineData("avatars/../channels.json")]
    [InlineData("../avatars/avatar.png")]
    [InlineData("channels.json")]
    [InlineData("settings.json")]
    [InlineData("avatars/nested/avatar.png")]
    [InlineData("C:\\Windows\\system32\\calc.exe")]
    [InlineData("/etc/passwd")]
    [InlineData("")]
    [InlineData(null)]
    public void Unsafe_or_foreign_relative_paths_are_refused(string? relativePath)
    {
        using var temp = new TempDirectory();
        var cache = new AvatarCache(temp.Path);

        Assert.Null(cache.Resolve(relativePath));
    }

    [Fact]
    public async Task A_stored_path_resolves_to_the_copied_file_and_can_be_deleted()
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("avatar.png");
        WriteImage(source, Png());
        var cache = new AvatarCache(temp.Path);

        var result = await cache.ImportAsync(source, TestContext.Current.CancellationToken);
        var absolute = cache.Resolve(result.RelativePath);

        Assert.NotNull(absolute);
        Assert.True(File.Exists(absolute));

        cache.Delete(result.RelativePath);

        Assert.False(File.Exists(absolute));
        Assert.True(File.Exists(source)); // the original chosen by the user is never deleted
    }

    [Fact]
    public void Deleting_an_unsafe_path_is_a_no_op()
    {
        using var temp = new TempDirectory();
        var protectedFile = temp.Combine("channels.json");
        File.WriteAllText(protectedFile, "{}");
        var cache = new AvatarCache(temp.Path);

        cache.Delete("channels.json");
        cache.Delete("avatars/../../channels.json");

        Assert.True(File.Exists(protectedFile));
    }

    [Fact]
    public async Task Two_imports_never_share_a_file_name()
    {
        using var temp = new TempDirectory();
        var source = temp.Combine("avatar.png");
        WriteImage(source, Png());
        var cache = new AvatarCache(temp.Path);

        var first = await cache.ImportAsync(source, TestContext.Current.CancellationToken);
        var second = await cache.ImportAsync(source, TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.RelativePath, second.RelativePath);
    }
}
