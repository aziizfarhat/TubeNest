using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;

namespace TubeNest.Tests;

/// <summary>
/// Guards the avatar cache cleanup: a file is only removed when no remaining channel references
/// it, and an orphan sweep never runs from an unsafe load or touches anything outside the folder.
/// </summary>
public class AvatarCleanupTests
{
    private sealed class Context : IDisposable
    {
        public Context(params Channel[] seed)
        {
            Library = TestData.CreateLibrary(seed);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Avatars = new AvatarCache(Temp.Path);
            Manager = new ChannelManager(Library, TestData.CreateCatalog(), Persistence, Avatars);
        }

        public TempDirectory Temp { get; } = new();

        public FakeChannelStore Store { get; } = new();

        public ChannelLibrary Library { get; }

        public ChannelLibraryPersistence Persistence { get; }

        public AvatarCache Avatars { get; }

        public ChannelManager Manager { get; }

        public void Dispose()
        {
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    private static string CreateAvatar(
        AvatarCache cache,
        string fileName,
        DateTimeOffset? modified = null)
    {
        Directory.CreateDirectory(cache.AvatarDirectory);
        var path = Path.Combine(cache.AvatarDirectory, fileName);
        File.WriteAllBytes(path, LibraryArchiveTestSupport.PngBytes);

        if (modified is not null)
        {
            File.SetLastWriteTimeUtc(path, modified.Value.UtcDateTime);
        }

        return AvatarCache.FolderName + "/" + fileName;
    }

    private static DateTimeOffset Old => DateTimeOffset.UtcNow.AddMinutes(-30);

    [Fact]
    public async Task An_exclusive_avatar_is_removed_with_its_channel()
    {
        var channel = TestData.CreateChannel("Solo");
        using var context = new Context(channel);
        channel.ThumbnailPath = CreateAvatar(context.Avatars, "solo.png", Old);
        var absolute = context.Avatars.Resolve(channel.ThumbnailPath)!;

        var result = await context.Manager.DeleteAsync(
            channel.Id,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.False(File.Exists(absolute));
    }

    [Fact]
    public async Task A_shared_avatar_is_kept_until_its_last_channel_is_deleted()
    {
        var first = TestData.CreateChannel("First");
        var second = TestData.CreateChannel("Second");
        using var context = new Context(first, second);
        var shared = CreateAvatar(context.Avatars, "shared.png", Old);
        first.ThumbnailPath = shared;
        second.ThumbnailPath = shared;
        var absolute = context.Avatars.Resolve(shared)!;

        await context.Manager.DeleteAsync(first.Id, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(absolute));

        await context.Manager.DeleteAsync(second.Id, TestContext.Current.CancellationToken);

        Assert.False(File.Exists(absolute));
    }

    [Fact]
    public async Task Replacing_an_avatar_removes_the_previous_file()
    {
        var channel = TestData.CreateChannel("Replace");
        using var context = new Context(channel);
        channel.ThumbnailPath = CreateAvatar(context.Avatars, "old.png", Old);
        var previous = context.Avatars.Resolve(channel.ThumbnailPath)!;

        var source = context.Temp.Combine("replacement.png");
        File.WriteAllBytes(source, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        var result = await context.Manager.UpdateAsync(
            channel.Id,
            new ChannelDraft
            {
                Name = channel.Name,
                Url = channel.Url,
                AvatarSourcePath = source,
            },
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(previous, context.Avatars.Resolve(channel.ThumbnailPath));
        Assert.False(File.Exists(previous));
        Assert.True(File.Exists(context.Avatars.Resolve(channel.ThumbnailPath)!));
    }

    [Fact]
    public void Sweep_removes_old_orphans_and_keeps_referenced_files()
    {
        using var context = new Context();
        var keep = CreateAvatar(context.Avatars, "keep.png", Old);
        CreateAvatar(context.Avatars, "orphan.png", Old);

        var result = context.Avatars.SweepOrphans(new[] { keep });

        Assert.Equal(1, result.DeletedCount);
        Assert.True(result.BytesFreed > 0);
        Assert.True(File.Exists(context.Avatars.Resolve(keep)!));
        Assert.False(File.Exists(Path.Combine(context.Avatars.AvatarDirectory, "orphan.png")));
    }

    [Fact]
    public void Sweep_leaves_recent_files_alone()
    {
        using var context = new Context();
        CreateAvatar(context.Avatars, "recent.png");

        var result = context.Avatars.SweepOrphans(Array.Empty<string>());

        Assert.Equal(0, result.DeletedCount);
        Assert.True(File.Exists(Path.Combine(context.Avatars.AvatarDirectory, "recent.png")));
    }

    [Fact]
    public void Sweep_never_touches_files_outside_the_avatar_folder()
    {
        using var context = new Context();
        var outside = context.Temp.Combine("outside.png");
        File.WriteAllBytes(outside, new byte[] { 9, 9, 9 });
        File.SetLastWriteTimeUtc(outside, Old.UtcDateTime);
        CreateAvatar(context.Avatars, "inside.png", Old);

        context.Avatars.SweepOrphans(new[] { "../outside.png", outside });

        Assert.True(File.Exists(outside));
        Assert.False(File.Exists(Path.Combine(context.Avatars.AvatarDirectory, "inside.png")));
    }

    [Fact]
    public void Sweep_writes_one_line_with_the_count_and_freed_bytes()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);

        try
        {
            using var context = new Context();
            CreateAvatar(context.Avatars, "orphan.png", Old);

            context.Avatars.SweepOrphans(Array.Empty<string>());

            var text = File.ReadAllText(Path.Combine(temp.Path, AppLog.FileName));
            Assert.Contains("[avatar-sweep]", text, StringComparison.Ordinal);
            Assert.Contains("Removed 1 orphaned avatar", text, StringComparison.Ordinal);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    [Theory]
    [InlineData(ChannelStoreLoadStatus.Failed)]
    [InlineData(ChannelStoreLoadStatus.Recovered)]
    [InlineData(ChannelStoreLoadStatus.Unknown)]
    public void Startup_sweep_is_refused_after_an_unsafe_load(ChannelStoreLoadStatus status)
    {
        using var context = new Context();
        var orphan = CreateAvatar(context.Avatars, "orphan.png", Old);
        var store = new FakeChannelStore { LastLoadStatus = status };

        var result = AvatarMaintenance.SweepAtStartup(
            store,
            context.Avatars,
            Array.Empty<Channel>());

        Assert.Equal(AvatarSweepResult.Empty, result);
        Assert.True(File.Exists(context.Avatars.Resolve(orphan)!));
    }

    [Fact]
    public void Startup_sweep_skips_when_sample_channels_are_loaded()
    {
        using var context = new Context();
        var orphan = CreateAvatar(context.Avatars, "orphan.png", Old);
        var sample = TestData.CreateChannel("Sample");
        sample.IsSample = true;
        var store = new FakeChannelStore { LastLoadStatus = ChannelStoreLoadStatus.Loaded };

        var result = AvatarMaintenance.SweepAtStartup(
            store,
            context.Avatars,
            new[] { sample });

        Assert.Equal(AvatarSweepResult.Empty, result);
        Assert.True(File.Exists(context.Avatars.Resolve(orphan)!));
    }

    [Fact]
    public void Startup_sweep_runs_after_a_normal_load()
    {
        using var context = new Context();
        CreateAvatar(context.Avatars, "orphan.png", Old);
        var store = new FakeChannelStore { LastLoadStatus = ChannelStoreLoadStatus.Loaded };

        var result = AvatarMaintenance.SweepAtStartup(
            store,
            context.Avatars,
            Array.Empty<Channel>());

        Assert.Equal(1, result.DeletedCount);
        Assert.False(File.Exists(Path.Combine(context.Avatars.AvatarDirectory, "orphan.png")));
    }

    [Fact]
    public async Task Import_replace_sweeps_old_orphans()
    {
        var oldChannel = TestData.CreateChannel("Old");
        using var harness = new LibraryTestHarness(new[] { oldChannel });
        var oldAvatar = CreateAvatar(harness.Avatars, "old.png", Old);

        var archive = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("New") });
        using var package = await harness.Reader.ReadAsync(
            archive,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(
            package,
            new LibraryImportOptions(LibraryImportMode.Replace, LibraryDuplicateStrategy.KeepExisting, false));
        await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(File.Exists(harness.Avatars.Resolve(oldAvatar)!));
    }

    [Fact]
    public async Task Restoring_a_backup_leaves_no_orphans()
    {
        var channel = TestData.CreateChannel("Kept");
        using var harness = new LibraryTestHarness(new[] { channel });
        channel.ThumbnailPath = CreateAvatar(harness.Avatars, "kept.png", Old);

        var backup = await harness.Backups.CreateAsync(
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(backup);

        var stray = CreateAvatar(harness.Avatars, "stray.png", Old);

        using var package = await harness.Reader.ReadAsync(
            backup!.Path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(
            package,
            new LibraryImportOptions(LibraryImportMode.Replace, LibraryDuplicateStrategy.KeepExisting, false));
        await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        var restored = Assert.Single(harness.Library);
        Assert.NotNull(restored.ThumbnailPath);
        Assert.True(File.Exists(harness.Avatars.Resolve(restored.ThumbnailPath)!));
        Assert.False(File.Exists(harness.Avatars.Resolve(stray)!));
    }
}
