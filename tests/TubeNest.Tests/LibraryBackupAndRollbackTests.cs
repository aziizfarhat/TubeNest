using System.IO.Compression;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Library;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class LibraryBackupAndRollbackTests
{
    [Fact]
    public async Task An_import_reports_backup_apply_and_done_progress()
    {
        using var harness = new LibraryTestHarness();
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, LibraryImportOptions.Default);
        var reports = new List<LibraryArchiveProgress>();
        var progress = new RecordingProgress<LibraryArchiveProgress>(reports);

        await harness.Applier.ApplyAsync(
            package,
            plan,
            progress,
            TestContext.Current.CancellationToken);

        Assert.Contains(reports, report => report.Stage == LibraryArchiveStage.BackingUp);
        Assert.Contains(reports, report => report.Stage == LibraryArchiveStage.Applying);
        Assert.Equal(LibraryArchiveStage.Done, reports[^1].Stage);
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

    private sealed class FlakyChannelStore : IChannelStore
    {
        private int _saves;

        public bool AlwaysFail { get; init; }

        public int SaveCount => _saves;

        public IReadOnlyList<Channel>? Load() => null;

        public Task SaveAsync(IReadOnlyList<Channel> channels, CancellationToken cancellationToken = default)
        {
            _saves++;
            if (AlwaysFail || _saves == 1)
            {
                throw new IOException("Simulated channel store failure.");
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task An_import_creates_a_backup_of_the_previous_library()
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        using var harness = new LibraryTestHarness(new[] { existing });

        var imported = LibraryArchiveTestSupport.Channel("Imported", sortOrder: 0);
        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { imported });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, LibraryImportOptions.Default);
        var report = await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(report.BackupPath));
        Assert.Single(harness.Backups.List());

        using var backup = ZipFile.OpenRead(report.BackupPath);
        var backedUp = LibraryArchiveTestSupport.ReadJson<ChannelDocument>(
            backup,
            LibraryArchiveFormat.ChannelsEntry).Channels;
        Assert.Equal("Existing", Assert.Single(backedUp).Name);

        Assert.Equal(
            new[] { "Existing", "Imported" },
            harness.Library.Select(channel => channel.Name));
    }

    [Fact]
    public async Task Automatic_backups_keep_only_the_five_most_recent_files()
    {
        using var harness = new LibraryTestHarness();

        LibraryBackupInfo? latest = null;
        for (var index = 0; index < LibraryBackupService.RetentionCount + 2; index++)
        {
            latest = await harness.Backups.CreateAsync(
                cancellationToken: TestContext.Current.CancellationToken);
        }

        var remaining = harness.Backups.List();
        Assert.Equal(LibraryBackupService.RetentionCount, remaining.Count);
        Assert.Equal(
            LibraryBackupService.RetentionCount,
            Directory.GetFiles(harness.Paths.BackupsDirectory, "*.zip").Length);
        Assert.NotNull(latest);
        Assert.True(File.Exists(latest!.Path));
    }

    [Fact]
    public async Task A_failed_apply_restores_the_previous_state_and_removes_copied_avatars()
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        var custom = LibraryArchiveTestSupport.CustomCategory("custom-a", "Photography");
        var settings = new AppSettings { Theme = AppTheme.Light, AccentColor = "#445566" };
        var store = new FlakyChannelStore();

        using var harness = new LibraryTestHarness(
            new[] { existing },
            TubeNest.Services.Categories.BuiltInCategories.Create().Append(custom).ToList(),
            settings,
            channelStore: store);

        var imported = LibraryArchiveTestSupport.Channel(
            "Imported",
            sortOrder: 0,
            thumbnailPath: "avatars/avatar.png");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { imported },
            avatars: new Dictionary<string, byte[]>
            {
                ["avatar.png"] = LibraryArchiveTestSupport.PngBytes,
            });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, LibraryImportOptions.Default);

        var error = await Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Applier.ApplyAsync(
                package,
                plan,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(LibraryArchiveError.ApplyFailed, error.Error);
        Assert.True(File.Exists(error.BackupPath));

        Assert.Equal("Existing", Assert.Single(harness.Library).Name);
        Assert.Equal(
            TubeNest.Services.Categories.BuiltInCategories.Create()
                .Append(custom)
                .Select(category => category.Id),
            harness.Catalog.Categories.Select(category => category.Id));
        Assert.Equal(settings, harness.Settings.Current);
        Assert.Equal(1, store.SaveCount);
        Assert.Equal("Existing", Assert.Single(new ChannelStore(harness.Paths.ChannelsFile).Load()!).Name);
        Assert.Equal(
            settings,
            new SettingsStore(harness.Paths.SettingsFile).Load());

        if (Directory.Exists(harness.Avatars.AvatarDirectory))
        {
            Assert.Empty(Directory.GetFiles(harness.Avatars.AvatarDirectory));
        }
    }

    [Fact]
    public async Task A_backup_failure_aborts_the_import_before_anything_is_written()
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        using var harness = new LibraryTestHarness(new[] { existing });

        // A file where the backups folder should be makes the automatic backup impossible.
        File.WriteAllText(harness.Paths.BackupsDirectory, "not a directory");

        var imported = LibraryArchiveTestSupport.Channel("Imported", sortOrder: 0);
        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { imported });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, LibraryImportOptions.Default);

        var error = await Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Applier.ApplyAsync(
                package,
                plan,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(LibraryArchiveError.BackupFailed, error.Error);
        Assert.Equal("Existing", Assert.Single(harness.Library).Name);
        Assert.False(File.Exists(harness.Paths.ChannelsFile));
    }

    [Fact]
    public async Task A_rollback_failure_is_reported_separately()
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        var store = new FlakyChannelStore { AlwaysFail = true };
        using var harness = new LibraryTestHarness(new[] { existing }, channelStore: store);

        // A directory where channels.json should be makes the independent recovery store fail too.
        Directory.CreateDirectory(harness.Paths.ChannelsFile);

        var imported = LibraryArchiveTestSupport.Channel("Imported", sortOrder: 0);
        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { imported });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, LibraryImportOptions.Default);

        var error = await Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Applier.ApplyAsync(
                package,
                plan,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(LibraryArchiveError.RestoreFailed, error.Error);
        Assert.True(File.Exists(error.BackupPath));
    }

    [Fact]
    public async Task An_automatic_backup_never_contains_the_secrets_file()
    {
        const string apiKey = "BACKUP-MUST-NOT-CONTAIN-THIS-KEY";
        using var harness = new LibraryTestHarness(new[] { LibraryArchiveTestSupport.Channel("Alpha") });
        File.WriteAllText(harness.Paths.SecretsFile, $"{{\"youTubeApiKey\":\"{apiKey}\"}}");

        var backup = await harness.Backups.CreateAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(backup.Path));
        Assert.False(LibraryArchiveTestSupport.ArchiveContainsText(backup.Path, apiKey));
        Assert.DoesNotContain(
            LibraryArchiveTestSupport.EntryNames(backup.Path),
            name => name.Equals(LibraryArchiveFormat.SecretsEntry, StringComparison.OrdinalIgnoreCase));
    }
}
