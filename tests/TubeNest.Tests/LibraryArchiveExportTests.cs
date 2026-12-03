using System.IO.Compression;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Library;
using TubeNest.Services.Themes;
using TubeNest.Services.Channels;

namespace TubeNest.Tests;

public class LibraryArchiveExportTests
{
    private const string ApiKey = "TEST-API-KEY-DO-NOT-EXPORT";

    private static AppSettings SampleSettings() => new()
    {
        Language = "fr",
        Theme = AppTheme.Dark,
        AccentColor = "#112233",
        DefaultView = LibraryViewMode.List,
        CardSize = CardSize.Large,
        SortOption = ChannelSortOption.NameAscending,
    };

    private static string WriteAvatar(LibraryTestHarness harness, string fileName = "local.png")
    {
        Directory.CreateDirectory(harness.Avatars.AvatarDirectory);
        var path = Path.Combine(harness.Avatars.AvatarDirectory, fileName);
        File.WriteAllBytes(path, LibraryArchiveTestSupport.PngBytes);
        return AvatarCache.FolderName + "/" + fileName;
    }

    [Fact]
    public async Task Export_writes_the_documented_entries_and_a_matching_manifest()
    {
        var avatarPath = "avatars/local.png";
        var withAvatar = LibraryArchiveTestSupport.Channel("WithAvatar", sortOrder: 0, thumbnailPath: avatarPath);
        var plain = LibraryArchiveTestSupport.Channel("Plain", sortOrder: 1);
        var custom = LibraryArchiveTestSupport.CustomCategory("custom-photo", "Photography");

        using var harness = new LibraryTestHarness(
            new[] { withAvatar, plain },
            BuiltInCategoryList(custom),
            SampleSettings());
        WriteAvatar(harness);

        var destination = harness.ArchivePath("export.zip");
        var result = await harness.Exporter.ExportAsync(
            destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Channels);
        Assert.Equal(BuiltInCategories.Create().Count + 1, result.Categories);
        Assert.Equal(1, result.CustomCategories);
        Assert.Equal(1, result.Avatars);
        Assert.Equal(1, result.MissingAvatars);
        Assert.True(File.Exists(destination));

        var names = LibraryArchiveTestSupport.EntryNames(destination);
        Assert.Contains(LibraryArchiveFormat.ManifestEntry, names);
        Assert.Contains(LibraryArchiveFormat.ChannelsEntry, names);
        Assert.Contains(LibraryArchiveFormat.CategoriesEntry, names);
        Assert.Contains(LibraryArchiveFormat.SettingsEntry, names);
        Assert.Contains(names, name => name.StartsWith(LibraryArchiveFormat.AvatarsFolder + "/", StringComparison.Ordinal));
        Assert.Equal(5, names.Count);

        using var archive = ZipFile.OpenRead(destination);

        var manifest = LibraryArchiveTestSupport.ReadJson<LibraryArchiveManifest>(
            archive,
            LibraryArchiveFormat.ManifestEntry);
        Assert.Equal(LibraryArchiveFormat.Name, manifest.Format);
        Assert.Equal(LibraryArchiveFormat.CurrentVersion, manifest.FormatVersion);
        Assert.Equal(AppInfo.Version, manifest.AppVersion);
        Assert.Equal(2, manifest.ChannelCount);
        Assert.Equal(BuiltInCategories.Create().Count + 1, manifest.CategoryCount);
        Assert.Equal(1, manifest.CustomCategoryCount);
        Assert.Equal(1, manifest.AvatarCount);

        var channels = LibraryArchiveTestSupport.ReadJson<ChannelDocument>(
            archive,
            LibraryArchiveFormat.ChannelsEntry).Channels;
        Assert.Equal(new[] { "WithAvatar", "Plain" }, channels.Select(channel => channel.Name));

        var avatarChannel = channels.Single(channel => channel.Name == "WithAvatar");
        Assert.NotNull(avatarChannel.ThumbnailPath);
        Assert.StartsWith(LibraryArchiveFormat.AvatarsFolder + "/", avatarChannel.ThumbnailPath);
        Assert.False(Path.IsPathRooted(avatarChannel.ThumbnailPath));
        Assert.Contains(avatarChannel.ThumbnailPath!, names);
        Assert.Equal(
            LibraryArchiveTestSupport.PngBytes,
            LibraryArchiveTestSupport.ReadBytes(archive, avatarChannel.ThumbnailPath!));

        var categories = LibraryArchiveTestSupport.ReadJson<CategoryDocument>(
            archive,
            LibraryArchiveFormat.CategoriesEntry);
        Assert.Contains("custom-photo", categories.CategoryOrder);
        Assert.Single(categories.CustomCategories);
    }

    [Fact]
    public async Task Export_never_includes_secrets_or_sample_channels()
    {
        var real = LibraryArchiveTestSupport.Channel("Real", sortOrder: 0);
        var sample = LibraryArchiveTestSupport.Channel("Fictional sample", sortOrder: 1, isSample: true);

        using var harness = new LibraryTestHarness(new[] { real, sample });
        File.WriteAllText(harness.Paths.SecretsFile, $"{{\"youTubeApiKey\":\"{ApiKey}\"}}");

        var destination = harness.ArchivePath("export.zip");
        await harness.Exporter.ExportAsync(destination, cancellationToken: TestContext.Current.CancellationToken);

        var names = LibraryArchiveTestSupport.EntryNames(destination);
        Assert.DoesNotContain(LibraryArchiveFormat.SecretsEntry, names);
        Assert.DoesNotContain(names, name => name.Contains("sample", StringComparison.OrdinalIgnoreCase));
        Assert.False(LibraryArchiveTestSupport.ArchiveContainsText(destination, ApiKey));
        Assert.False(LibraryArchiveTestSupport.ArchiveContainsText(destination, "Fictional sample"));

        using var archive = ZipFile.OpenRead(destination);
        var channels = LibraryArchiveTestSupport.ReadJson<ChannelDocument>(
            archive,
            LibraryArchiveFormat.ChannelsEntry).Channels;
        Assert.Equal("Real", Assert.Single(channels).Name);

        var settingsText = LibraryArchiveTestSupport.ReadText(archive, LibraryArchiveFormat.SettingsEntry);
        Assert.False(settingsText.Contains("language", StringComparison.OrdinalIgnoreCase));
        Assert.False(settingsText.Contains(ApiKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Export_records_appearance_view_and_sort_only()
    {
        using var harness = new LibraryTestHarness(settings: SampleSettings());
        var destination = harness.ArchivePath("export.zip");

        await harness.Exporter.ExportAsync(destination, cancellationToken: TestContext.Current.CancellationToken);

        using var archive = ZipFile.OpenRead(destination);
        var settings = LibraryArchiveTestSupport.ReadJson<LibraryArchiveSettingsDocument>(
            archive,
            LibraryArchiveFormat.SettingsEntry);

        Assert.Equal(nameof(AppTheme.Dark), settings.Theme);
        Assert.Equal("#112233", settings.AccentColor);
        Assert.Equal(nameof(LibraryViewMode.List), settings.DefaultView);
        Assert.Equal(nameof(CardSize.Large), settings.CardSize);
        Assert.Equal(nameof(ChannelSortOption.NameAscending), settings.SortOption);
        Assert.Equal(LibraryArchiveSettingsDocument.CurrentSchemaVersion, settings.SchemaVersion);
    }

    [Fact]
    public async Task Export_skips_missing_or_invalid_avatars_and_reports_them()
    {
        var missing = LibraryArchiveTestSupport.Channel(
            "Missing",
            sortOrder: 0,
            thumbnailPath: "avatars/missing.png");

        using var harness = new LibraryTestHarness(new[] { missing });
        var destination = harness.ArchivePath("export.zip");

        var result = await harness.Exporter.ExportAsync(
            destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, result.Avatars);
        Assert.Equal(1, result.MissingAvatars);

        using var archive = ZipFile.OpenRead(destination);
        var channels = LibraryArchiveTestSupport.ReadJson<ChannelDocument>(
            archive,
            LibraryArchiveFormat.ChannelsEntry).Channels;
        Assert.Null(Assert.Single(channels).ThumbnailPath);
    }

    [Fact]
    public async Task A_cancelled_export_leaves_no_destination_or_temporary_file()
    {
        var withAvatar = LibraryArchiveTestSupport.Channel(
            "WithAvatar",
            thumbnailPath: "avatars/local.png");

        using var harness = new LibraryTestHarness(new[] { withAvatar });
        WriteAvatar(harness);

        var destination = harness.ArchivePath("export.zip");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            harness.Exporter.ExportAsync(destination, cancellationToken: cancellation.Token));

        Assert.False(File.Exists(destination));
        Assert.Empty(Directory.GetFiles(harness.DataDirectory, "*.tmp-*"));
    }

    [Fact]
    public async Task Export_reports_progress_from_preparing_to_done()
    {
        using var harness = new LibraryTestHarness(
            new[] { LibraryArchiveTestSupport.Channel("Alpha") });
        var reports = new List<LibraryArchiveProgress>();
        var progress = new RecordingProgress<LibraryArchiveProgress>(reports);

        await harness.Exporter.ExportAsync(
            harness.ArchivePath(),
            progress,
            TestContext.Current.CancellationToken);

        Assert.Contains(reports, report => report.Stage == LibraryArchiveStage.Preparing);
        Assert.Contains(reports, report => report.Stage == LibraryArchiveStage.Writing);
        var last = reports[^1];
        Assert.Equal(LibraryArchiveStage.Done, last.Stage);
        Assert.Equal(1, last.Fraction);
    }

    private sealed class RecordingProgress<T> : IProgress<T>
    {
        private readonly List<T> _values;

        public RecordingProgress(List<T> values)
        {
            _values = values;
        }

        public void Report(T value) => _values.Add(value);
    }

    private static IReadOnlyList<Category> BuiltInCategoryList(params Category[] custom)
    {
        var builtIns = TubeNest.Services.Categories.BuiltInCategories.Create();
        return builtIns.Concat(custom).ToList();
    }
}
