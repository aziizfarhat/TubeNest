using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Regression tests for the data-safety pass: load health, write gating, deep snapshots, the
/// shared save queue, failure reporting and the fire-and-forget safety net.
/// </summary>
public class DataSafetyTests
{
    // ---------------------------------------------------------------- shared save queue

    [Fact]
    public async Task Save_queue_writes_snapshots_in_order()
    {
        var saved = new List<string>();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new SerializedSaveQueue<string>(async (value, _) =>
        {
            saved.Add(value);
            if (value == "a")
            {
                firstStarted.TrySetResult();
                await release.Task.ConfigureAwait(false);
            }
        }, "test-queue");

        var cancellationToken = TestContext.Current.CancellationToken;
        var first = queue.EnqueueAsync("a", cancellationToken);
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        var second = queue.EnqueueAsync("b", cancellationToken);
        var third = queue.EnqueueAsync("c", cancellationToken);
        release.SetResult();

        await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await queue.FlushAsync(cancellationToken);

        Assert.Equal(new[] { "a", "b", "c" }, saved);
        Assert.False(queue.HasUnsavedChanges);
    }

    [Fact]
    public async Task Save_queue_reports_a_failure_and_clears_it_after_a_successful_retry()
    {
        var attempts = 0;
        var queue = new SerializedSaveQueue<string>((_, _) =>
        {
            attempts++;
            return attempts == 1
                ? Task.FromException(new IOException("disk full"))
                : Task.CompletedTask;
        }, "test-queue");

        await queue.EnqueueAsync("snapshot", TestContext.Current.CancellationToken);
        await queue.FlushAsync(TestContext.Current.CancellationToken);

        Assert.IsType<IOException>(queue.LastError);
        Assert.True(queue.HasUnsavedChanges);

        await queue.EnqueueAsync("snapshot", TestContext.Current.CancellationToken);
        await queue.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Null(queue.LastError);
        Assert.False(queue.HasUnsavedChanges);
    }

    [Fact]
    public async Task Save_queue_can_coalesce_to_the_newest_pending_snapshot()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var saved = new List<string>();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new SerializedSaveQueue<string>(async (value, _) =>
        {
            saved.Add(value);
            if (value == "1")
            {
                firstStarted.TrySetResult();
                await release.Task.ConfigureAwait(false);
            }
        }, "test-queue", coalesce: true);

        var first = queue.EnqueueAsync("1", cancellationToken);
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        _ = queue.EnqueueAsync("2", cancellationToken);
        _ = queue.EnqueueAsync("3", cancellationToken);
        release.SetResult();

        await first.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await queue.FlushAsync(cancellationToken);

        Assert.Equal(new[] { "1", "3" }, saved);
    }

    [Fact]
    public async Task Cancelling_the_wait_does_not_cancel_the_queued_write()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var saved = false;
        var queue = new SerializedSaveQueue<string>(async (_, _) =>
        {
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            saved = true;
        }, "test-queue");

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => queue.EnqueueAsync("snapshot", cancellation.Token));
        await queue.FlushAsync(cancellationToken);

        Assert.True(saved);
    }

    // ---------------------------------------------------------------- load health and gating

    [Fact]
    public async Task A_failed_channel_load_blocks_activation_and_every_write()
    {
        var store = new FakeChannelStore
        {
            LastLoadStatus = StoreLoadStatus.Failed,
        };
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);

        persistence.Activate();
        library.Add(TestData.CreateChannel("Alpha"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.True(persistence.IsWriteBlocked);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Failed_and_recovered_loads_never_use_sample_data()
    {
        foreach (var status in new[] { StoreLoadStatus.Failed, StoreLoadStatus.Recovered })
        {
            var store = new FakeChannelStore
            {
                LoadResult = null,
                LastLoadStatus = status,
            };

            var library = ChannelLibraryFactory.Create(store, useSeedData: true);

            Assert.Empty(library);
        }
    }

    [Fact]
    public void A_missing_channel_file_may_still_use_the_development_samples()
    {
        var store = new FakeChannelStore
        {
            LoadResult = null,
            LastLoadStatus = StoreLoadStatus.Missing,
        };

        var library = ChannelLibraryFactory.Create(store, useSeedData: true);

#if DEBUG
        Assert.NotEmpty(library);
#else
        Assert.Empty(library);
#endif
    }

    [Fact]
    public void The_startup_report_blocks_on_failed_channels_or_categories()
    {
        var report = new StartupLoadReport
        {
            Channels = StoreLoadStatus.Failed,
            Categories = StoreLoadStatus.Loaded,
        };

        Assert.True(report.IsBlocked);

        report.Channels = StoreLoadStatus.Loaded;
        report.Categories = StoreLoadStatus.Failed;
        Assert.True(report.IsBlocked);

        report.Categories = StoreLoadStatus.Recovered;
        Assert.False(report.IsBlocked);
        Assert.True(report.HasRecoveredData);
        Assert.Contains("Storage.Notice.CategoriesRecovered", report.NoticeKeys());
    }

    [Fact]
    public async Task A_channel_store_refuses_to_write_after_an_unreadable_load()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        await File.WriteAllTextAsync(path, "{ not a library", TestContext.Current.CancellationToken);

        var store = new ChannelStore(path);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(store.Load());
            Assert.Equal(StoreLoadStatus.Failed, store.LastLoadStatus);
        }

        await Assert.ThrowsAsync<StoreUnavailableException>(
            () => store.SaveAsync(Array.Empty<Channel>(), TestContext.Current.CancellationToken));
        Assert.Equal("{ not a library", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unreadable_channel_file_blocks_startup_persistence_without_overwriting_it()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("channels.json");
        const string original = "{ not a library";
        await File.WriteAllTextAsync(path, original, TestContext.Current.CancellationToken);

        ServiceProvider services;
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // The read retries run synchronously here, so the lock is still held when the
            // composition root decides whether the store may be written.
            services = CompositionRoot.Build(new CompositionRootOptions
            {
                DataDirectory = temp.Path,
                UseDevelopmentSeedData = false,
            });
        }

        using var _ = services;
        var report = services.GetRequiredService<StartupLoadReport>();
        var persistence = services.GetRequiredService<ChannelLibraryPersistence>();

        Assert.Equal(StoreLoadStatus.Failed, report.Channels);
        Assert.True(report.IsBlocked);
        Assert.True(persistence.IsWriteBlocked);

        services.GetRequiredService<ChannelLibrary>().Add(TestData.CreateChannel("Alpha"));
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(original, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    // ---------------------------------------------------------------- snapshots and services

    [Fact]
    public async Task A_queued_snapshot_is_a_deep_copy_taken_at_enqueue_time()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new FakeChannelStore
        {
            SaveOverride = async _ => await release.Task.ConfigureAwait(false),
        };
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();

        var channel = TestData.CreateChannel("Original");
        library.Add(channel);
        channel.Name = "Changed later";
        channel.Description = "Changed later";

        release.SetResult();
        await persistence.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal("Original", Assert.Single(saved).Name);
        Assert.Null(Assert.Single(saved).Description);
    }

    [Fact]
    public void Settings_changes_are_never_written_after_a_failed_load()
    {
        var store = new FakeSettingsStore
        {
            LastLoadStatus = StoreLoadStatus.Failed,
        };
        var service = new SettingsService(store);

        Assert.True(service.IsWriteBlocked);
        service.Update(current => current with { Language = "fr" });

        Assert.Equal("fr", service.Current.Language);
        Assert.True(service.HasUnsavedChanges);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task Category_changes_are_never_written_after_a_failed_load()
    {
        var library = TestData.CreateLibrary();
        var channelStore = new FakeChannelStore();
        using var channelPersistence = new ChannelLibraryPersistence(library, channelStore);
        var store = new FakeCategoryStore
        {
            LastLoadStatus = StoreLoadStatus.Failed,
        };
        var manager = new CategoryManager(
            TestData.CreateCatalog(),
            library,
            store,
            channelPersistence);

        var result = manager.Create(new CategoryDraft
        {
            BaseName = "Photography",
            Icon = "tag",
            Color = "#112233",
        });
        await manager.FlushAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        Assert.True(manager.IsWriteBlocked);
        Assert.True(manager.HasUnsavedChanges);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task Async_channel_writes_report_a_save_failure_and_keep_the_change_in_memory()
    {
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.FromException(new IOException("read-only")),
        };
        var library = TestData.CreateLibrary();
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();
        using var temp = new TempDirectory();
        var manager = new ChannelManager(
            library,
            TestData.CreateCatalog(),
            persistence,
            new AvatarCache(temp.Path));

        var result = await manager.CreateAsync(
            new ChannelDraft
            {
                Name = "Deep Field",
                Url = "https://www.youtube.com/@deepfield",
            },
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ChannelValidationError.SaveFailed, result.Error);
        Assert.Single(library);
        Assert.True(persistence.HasUnsavedChanges);
        Assert.IsType<IOException>(persistence.LastError);
    }

    [Fact]
    public async Task A_failed_update_does_not_delete_the_previous_avatar()
    {
        using var temp = new TempDirectory();
        var avatarFolder = Path.Combine(temp.Path, AvatarCache.FolderName);
        Directory.CreateDirectory(avatarFolder);
        var avatarPath = Path.Combine(avatarFolder, "old.png");
        await File.WriteAllBytesAsync(avatarPath, new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);

        var channel = TestData.CreateChannel("Deep Field");
        channel.ThumbnailPath = AvatarCache.FolderName + "/old.png";
        var library = TestData.CreateLibrary(channel);
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.FromException(new IOException("read-only")),
        };
        using var persistence = new ChannelLibraryPersistence(library, store);
        persistence.Activate();
        var manager = new ChannelManager(
            library,
            TestData.CreateCatalog(),
            persistence,
            new AvatarCache(temp.Path));

        var result = await manager.UpdateAsync(
            channel.Id,
            new ChannelDraft
            {
                Name = "Deep Field",
                Url = "https://www.youtube.com/@deepfield",
                RemoveAvatar = true,
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(ChannelValidationError.SaveFailed, result.Error);
        Assert.True(File.Exists(avatarPath));
        Assert.Null(channel.ThumbnailPath);
    }

    [Fact]
    public async Task A_blocked_library_refuses_every_change()
    {
        var store = new FakeChannelStore
        {
            LastLoadStatus = StoreLoadStatus.Failed,
        };
        var channel = TestData.CreateChannel("Alpha");
        var originalName = channel.Name;
        var library = TestData.CreateLibrary(channel);
        using var persistence = new ChannelLibraryPersistence(library, store);
        var manager = new ChannelManager(
            library,
            TestData.CreateCatalog(),
            persistence,
            new AvatarCache(Path.GetTempPath()));
        var cancellationToken = TestContext.Current.CancellationToken;

        var favorite = manager.ToggleFavorite(channel.Id);
        Assert.Equal(ChannelValidationError.SaveFailed, favorite.Error);
        Assert.False(channel.IsFavorite);

        var update = await manager.UpdateAsync(
            channel.Id,
            new ChannelDraft { Name = "Renamed", Url = channel.Url },
            cancellationToken);
        Assert.Equal(ChannelValidationError.SaveFailed, update.Error);
        Assert.Equal(originalName, channel.Name);

        var delete = await manager.DeleteAsync(channel.Id, cancellationToken);
        Assert.Equal(ChannelValidationError.SaveFailed, delete.Error);
        Assert.Single(library);

        var deleteMany = await manager.DeleteManyAsync([channel.Id], cancellationToken);
        Assert.Equal(ChannelValidationError.SaveFailed, deleteMany.Error);
        Assert.Single(library);
        Assert.Empty(store.Saved);
    }

    // ---------------------------------------------------------------- banner and safety net

    [AvaloniaFact]
    public async Task The_shell_shows_unsaved_changes_and_clears_them_after_a_retry()
    {
        var store = new FakeChannelStore
        {
            SaveOverride = _ => Task.FromException(new IOException("read-only")),
        };
        var library = TestData.CreateLibrary();
        using var channels = new ChannelLibraryPersistence(library, store);
        channels.Activate();
        var catalog = TestData.CreateCatalog();
        var categories = new CategoryManager(catalog, library, new FakeCategoryStore(), channels);
        var settings = new SettingsService(new FakeSettingsStore());
        var report = new StartupLoadReport();
        using var monitor = new PersistenceStatusMonitor(
            channels,
            categories,
            settings,
            report,
            new InlineUiDispatcher());
        var viewModel = new MainWindowViewModel(
            library,
            catalog,
            TestData.CreateLocalization(),
            new RecordingSettingsService(),
            persistenceStatus: monitor,
            startupLoad: report);

        library.Add(TestData.CreateChannel("Alpha"));
        await WaitUntilAsync(
            () => channels.HasUnsavedChanges && channels.LastError is not null,
            TestContext.Current.CancellationToken);
        await WaitUntilAsync(
            () => viewModel.HasUnsavedChanges,
            TestContext.Current.CancellationToken);

        store.SaveOverride = null;
        await viewModel.RetrySavesCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasUnsavedChanges);
        Assert.False(channels.HasUnsavedChanges);
    }

    [Fact]
    public async Task Fire_and_forget_logs_and_notifies_an_unexpected_exception()
    {
        using var temp = new TempDirectory();
        AppLog.Initialize(temp.Path);
        try
        {
            var reported = new TaskCompletionSource<Exception>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            FireAndForget.Run(
                async () =>
                {
                    await Task.Yield();
                    throw new InvalidOperationException("boom");
                },
                "data-safety-test",
                exception => reported.TrySetResult(exception));

            var exception = await reported.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Assert.IsType<InvalidOperationException>(exception);

            var logPath = Path.Combine(temp.Path, AppLog.FileName);
            Assert.True(File.Exists(logPath));
            var log = await File.ReadAllTextAsync(logPath, TestContext.Current.CancellationToken);
            Assert.Contains("[data-safety-test]", log);
            Assert.Contains("InvalidOperationException", log);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The expected state was not reached in time.");
            }

            await Task.Delay(10, cancellationToken);
        }
    }
}
