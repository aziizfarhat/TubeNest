using System.IO.Compression;
using System.Text;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Library;

namespace TubeNest.Tests;

public class LibraryArchiveValidationTests
{
    private static Task<LibraryArchiveException> ReadError(LibraryTestHarness harness, string path) =>
        Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Reader.ReadAsync(path, cancellationToken: TestContext.Current.CancellationToken));

    private static void WriteValidManifest(ZipArchive archive) =>
        LibraryArchiveTestSupport.WriteJson(
            archive,
            LibraryArchiveFormat.ManifestEntry,
            LibraryArchiveTestSupport.Manifest());

    private static void WriteValidChannels(ZipArchive archive) =>
        LibraryArchiveTestSupport.WriteJson(
            archive,
            LibraryArchiveFormat.ChannelsEntry,
            new ChannelDocument
            {
                Channels = new List<Channel> { LibraryArchiveTestSupport.Channel("Alpha") },
            });

    [Fact]
    public async Task An_archive_from_a_newer_format_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") },
            formatVersion: LibraryArchiveFormat.CurrentVersion + 1);

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.FutureFormat, error.Error);
    }

    [Fact]
    public async Task An_archive_with_a_newer_channel_schema_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") },
            channelsSchemaVersion: ChannelStore.CurrentSchemaVersion + 1);

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.FutureFormat, error.Error);
    }

    [Fact]
    public async Task A_corrupted_zip_is_rejected_as_not_a_zip()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath("broken.zip");
        File.WriteAllText(path, "this is not a zip archive");

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.NotAZip, error.Error);
    }

    [Fact]
    public async Task An_archive_without_a_manifest_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive => WriteValidChannels(archive));

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.MissingManifest, error.Error);
    }

    [Fact]
    public async Task An_archive_whose_manifest_names_another_product_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            LibraryArchiveTestSupport.WriteJson(
                archive,
                LibraryArchiveFormat.ManifestEntry,
                new LibraryArchiveManifest { Format = "another-app" });
            WriteValidChannels(archive);
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.InvalidManifest, error.Error);
    }

    [Fact]
    public async Task An_archive_without_a_channel_document_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, WriteValidManifest);

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.MissingChannels, error.Error);
    }

    [Fact]
    public async Task Malformed_json_inside_the_archive_is_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            LibraryArchiveTestSupport.WriteText(archive, LibraryArchiveFormat.ChannelsEntry, "{");
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.InvalidJson, error.Error);
    }

    [Theory]
    [InlineData("../evil.json")]
    [InlineData("avatars/../../evil.png")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/evil.json")]
    [InlineData("avatars\\evil.png")]
    public async Task Traversal_and_absolute_entry_names_are_rejected(string entryName)
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            LibraryArchiveTestSupport.WriteText(archive, entryName, "payload");
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.UnsafeEntry, error.Error);
    }

    [Fact]
    public async Task Duplicate_entry_names_are_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            WriteValidChannels(archive);
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.DuplicateEntry, error.Error);
    }

    [Fact]
    public async Task Unknown_entries_are_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            LibraryArchiveTestSupport.WriteText(archive, "notes.txt", "hello");
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.UnknownEntry, error.Error);
    }

    [Fact]
    public async Task An_oversized_avatar_is_rejected_before_it_is_read()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        var oversized = new byte[LibraryArchiveReader.MaxAvatarEntryBytes + 1];

        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            LibraryArchiveTestSupport.WriteBytes(archive, "avatars/huge.png", oversized);
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.ArchiveTooLarge, error.Error);
    }

    [Fact]
    public async Task A_high_compression_ratio_is_rejected_as_a_zip_bomb()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();
        var zeros = new byte[2 * 1024 * 1024];

        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            LibraryArchiveTestSupport.WriteBytes(archive, "avatars/bomb.png", zeros);
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.CompressionRatioExceeded, error.Error);
    }

    [Fact]
    public async Task Too_many_entries_are_rejected()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();

        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            for (var index = 0; index <= LibraryArchiveReader.MaxEntryCount; index++)
            {
                archive.CreateEntry($"entry-{index}.txt");
            }
        });

        var error = await ReadError(harness, path);

        Assert.Equal(LibraryArchiveError.TooManyEntries, error.Error);
    }

    [Fact]
    public async Task A_secrets_file_inside_the_archive_is_ignored_with_a_warning()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath();

        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            WriteValidManifest(archive);
            WriteValidChannels(archive);
            LibraryArchiveTestSupport.WriteText(
                archive,
                LibraryArchiveFormat.SecretsEntry,
                "{\"youTubeApiKey\":\"SHOULD-NEVER-IMPORT\"}");
        });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(package.Channels);
        Assert.Contains(
            package.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.CredentialsIgnored &&
                       warning.Detail == LibraryArchiveFormat.SecretsEntry);
    }

    [Theory]
    [InlineData("channels.json", true)]
    [InlineData("avatars/a.png", true)]
    [InlineData("avatars/", true)]
    [InlineData("folder/a.png", true)]
    [InlineData("", false)]
    [InlineData("avatars//a.png", false)]
    [InlineData("avatars/./a.png", false)]
    [InlineData("avatars/../a.png", false)]
    [InlineData("avatars\\a.png", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("C:/evil", false)]
    [InlineData("a\u0000b", false)]
    public void Entry_name_safety_matches_the_documented_contract(string entryName, bool expected)
    {
        Assert.Equal(expected, LibraryArchiveReader.IsSafeEntryName(entryName));
    }
}
