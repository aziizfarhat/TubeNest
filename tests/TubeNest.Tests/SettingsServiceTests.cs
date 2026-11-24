using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void Loads_the_current_settings_from_the_store()
    {
        var store = new FakeSettingsStore
        {
            LoadResult = new AppSettings { Language = "fr", Theme = AppTheme.Dark },
        };

        var service = new SettingsService(store);

        Assert.Equal("fr", service.Current.Language);
        Assert.Equal(AppTheme.Dark, service.Current.Theme);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Update_changes_current_and_raises_changed()
    {
        var service = new SettingsService(new FakeSettingsStore());
        var raised = 0;
        service.Changed += (_, _) => raised++;

        service.Update(current => current with { Language = "fr" });

        Assert.Equal("fr", service.Current.Language);
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Update_queues_a_write_that_flush_awaits()
    {
        var store = new FakeSettingsStore();
        var service = new SettingsService(store);

        service.Update(current => current with
        {
            Language = "fr",
            Theme = AppTheme.Dark,
            AccentColor = "#112233",
            DefaultView = LibraryViewMode.List,
            CardSize = CardSize.Small,
        });
        await service.FlushAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved);
        Assert.Equal("fr", saved.Language);
        Assert.Equal(AppTheme.Dark, saved.Theme);
        Assert.Equal("#112233", saved.AccentColor);
        Assert.Equal(LibraryViewMode.List, saved.DefaultView);
        Assert.Equal(CardSize.Small, saved.CardSize);
        Assert.Null(service.LastError);
    }

    [Fact]
    public async Task Rapid_updates_are_written_in_order_and_the_last_value_wins()
    {
        var store = new FakeSettingsStore
        {
            // Slows the writes enough that an unordered implementation would overlap them.
            SaveOverride = _ => Task.Delay(15),
        };
        var service = new SettingsService(store);

        for (var index = 0; index < 10; index++)
        {
            var language = $"l{index}";
            service.Update(current => current with { Language = language });
        }

        await service.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(10, store.Saved.Count);
        Assert.Equal(
            Enumerable.Range(0, 10).Select(index => $"l{index}"),
            store.Saved.Select(settings => settings.Language));
        Assert.Equal("l9", service.Current.Language);
    }

    [Fact]
    public async Task An_unchanged_setting_is_not_written_again()
    {
        var store = new FakeSettingsStore();
        var service = new SettingsService(store);

        service.Update(current => current with { Language = "fr" });
        service.Update(current => current with { Language = "fr" });
        await service.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public async Task A_failed_write_is_captured_and_does_not_block_later_writes()
    {
        var shouldFail = true;
        var store = new FakeSettingsStore
        {
            SaveOverride = _ => shouldFail
                ? Task.FromException(new IOException("disk full"))
                : Task.CompletedTask,
        };
        var service = new SettingsService(store);

        service.Update(current => current with { Language = "fr" });
        await service.FlushAsync(TestContext.Current.CancellationToken);

        Assert.IsType<IOException>(service.LastError);

        shouldFail = false;
        service.Update(current => current with { Language = "de" });
        await service.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Null(service.LastError);
        Assert.Equal("de", store.Saved[^1].Language);
    }

    [Fact]
    public void Construction_does_not_trigger_a_write()
    {
        var store = new FakeSettingsStore();

        _ = new SettingsService(store);

        Assert.Equal(0, store.SaveCount);
    }
}
