using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;
using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;

namespace TubeNest.Tests;

/// <summary>
/// End-to-end flows over real stores in temporary folders. No test touches the user profile, the
/// clock or the network: metadata comes from <see cref="FakeYouTubeService"/>.
/// </summary>
public class IntegrationFlowTests
{
    private static CompositionRootOptions Options(TempDirectory directory) => new()
    {
        DataDirectory = directory.Path,
        UseDevelopmentSeedData = false,
    };

    [AvaloniaFact]
    public async Task Add_edit_reorder_restart_export_and_import_reproduce_the_same_library()
    {
        using var sourceDirectory = new TempDirectory();
        using var targetDirectory = new TempDirectory();
        using var archiveDirectory = new TempDirectory();
        var archivePath = Path.Combine(archiveDirectory.Path, "library.zip");
        Guid editedId;

        using (var source = CompositionRoot.Build(Options(sourceDirectory)))
        {
            var manager = source.GetRequiredService<ChannelManager>();

            var beta = await manager.CreateAsync(new ChannelDraft
            {
                Name = "Beta",
                Url = "https://www.youtube.com/@beta",
                CategoryId = BuiltInCategories.ScienceId,
                Notes = "second",
            });
            Assert.True(beta.IsSuccess);

            var alpha = await manager.CreateAsync(new ChannelDraft
            {
                Name = "Alpha",
                Url = "https://www.youtube.com/@alpha",
            });
            Assert.True(alpha.IsSuccess);
            editedId = alpha.Channel!.Id;

            var edited = await manager.UpdateAsync(editedId, new ChannelDraft
            {
                Name = "Alpha Edited",
                Url = "https://www.youtube.com/@alpha",
                Notes = "edited notes",
            });
            Assert.True(edited.IsSuccess);

            var reordered = manager.Reorder(
                editedId,
                beta.Channel!.Id,
                placeAfter: true,
                new[] { editedId, beta.Channel.Id });
            Assert.True(reordered.IsSuccess);

            await manager.FlushAsync();
        }

        using (var source = CompositionRoot.Build(Options(sourceDirectory)))
        {
            var names = source.GetRequiredService<ChannelLibrary>()
                .OrderBy(channel => channel.SortOrder)
                .Select(channel => channel.Name);
            Assert.Equal(new[] { "Beta", "Alpha Edited" }, names);

            var export = await source.GetRequiredService<LibraryTransferService>()
                .ExportAsync(archivePath);
            Assert.Equal(2, export.Channels);
        }

        using (var target = CompositionRoot.Build(Options(targetDirectory)))
        {
            var transfer = target.GetRequiredService<LibraryTransferService>();
            using var package = await transfer.ReadAsync(archivePath);
            var plan = transfer.Plan(
                package,
                new LibraryImportOptions(
                    LibraryImportMode.Replace,
                    LibraryDuplicateStrategy.KeepExisting,
                    ImportAppearance: false));

            await transfer.ApplyAsync(package, plan);
            await target.GetRequiredService<ChannelLibraryPersistence>().FlushAsync();
        }

        using var restored = CompositionRoot.Build(Options(targetDirectory));
        var restoredChannels = restored.GetRequiredService<ChannelLibrary>()
            .OrderBy(channel => channel.SortOrder)
            .ToList();

        Assert.Equal(new[] { "Beta", "Alpha Edited" }, restoredChannels.Select(channel => channel.Name));
        var editedChannel = Assert.Single(restoredChannels, channel => channel.Id == editedId);
        Assert.Equal("edited notes", editedChannel.CustomNotes);
        Assert.Equal("Alpha Edited", editedChannel.Name);
        Assert.Equal(BuiltInCategories.ScienceId, restoredChannels[0].CategoryId);
    }

    [AvaloniaFact]
    public async Task Refresh_with_mocked_api_goes_through_confirmation_and_survives_a_restart()
    {
        using var directory = new TempDirectory();
        var realChannelId = "UCabcdefghijklmnopqrstuv";
        Guid channelId;

        using (var services = CompositionRoot.Build(Options(directory)))
        {
            var library = services.GetRequiredService<ChannelLibrary>();
            var manager = services.GetRequiredService<ChannelManager>();

            var created = await manager.CreateAsync(new ChannelDraft
            {
                Name = "Manual",
                Url = "https://www.youtube.com/@manual",
                Notes = "keep me",
            });
            Assert.True(created.IsSuccess);
            channelId = created.Channel!.Id;

            var refreshManager = new ChannelManager(
                library,
                services.GetRequiredService<CategoryCatalog>(),
                services.GetRequiredService<ChannelLibraryPersistence>(),
                services.GetRequiredService<AvatarCache>(),
                new FakeYouTubeService(_ => new ChannelMetadata
                {
                    ChannelId = realChannelId,
                    Name = "API Name",
                    Handle = "@apihandle",
                    Description = "API description",
                }),
                new FakeAvatarDownloader());

            var viewModel = TestData.CreateViewModel(
                library,
                channelManager: refreshManager,
                localization: TestData.CreateLocalization(),
                notificationScheduler: new FakeNotificationScheduler());
            var confirmations = 0;
            viewModel.ConfirmRefreshOverwrite = _ =>
            {
                confirmations++;
                return Task.FromResult(true);
            };

            try
            {
                var visible = Assert.Single(viewModel.VisibleChannels);
                await viewModel.RefreshMetadataAsync(visible);

                Assert.Equal(1, confirmations);
                Assert.True(viewModel.HasNotification);
                Assert.False(viewModel.IsNotificationError);
            }
            finally
            {
                viewModel.Dispose();
            }

            await refreshManager.FlushAsync();
        }

        using var restarted = CompositionRoot.Build(Options(directory));
        var refreshed = restarted.GetRequiredService<ChannelLibrary>().Single(channel => channel.Id == channelId);
        Assert.Equal("API Name", refreshed.Name);
        Assert.Equal("@apihandle", refreshed.Handle);
        Assert.Equal("API description", refreshed.Description);
        Assert.Equal("keep me", refreshed.CustomNotes);
        Assert.Equal(realChannelId, refreshed.ChannelId);
    }

    [AvaloniaFact]
    public async Task Category_deletion_reassigns_channels_and_persists_across_restart()
    {
        using var directory = new TempDirectory();
        string categoryId;
        Guid channelId;

        using (var services = CompositionRoot.Build(Options(directory)))
        {
            var categories = services.GetRequiredService<CategoryManager>();
            var created = categories.Create(new CategoryDraft
            {
                BaseName = "Temporary",
                Icon = "tag",
                Color = "#123456",
            });
            Assert.True(created.IsValid);
            categoryId = categories.Categories.Single(category => category.BaseName == "Temporary").Id;

            var channel = await services.GetRequiredService<ChannelManager>().CreateAsync(new ChannelDraft
            {
                Name = "Moved",
                Url = "https://www.youtube.com/@moved",
                CategoryId = categoryId,
            });
            Assert.True(channel.IsSuccess);
            channelId = channel.Channel!.Id;

            var deleted = categories.Delete(categoryId, BuiltInCategories.ScienceId);
            Assert.True(deleted.IsValid);

            await categories.FlushAsync();
            await services.GetRequiredService<ChannelManager>().FlushAsync();
        }

        using var restarted = CompositionRoot.Build(Options(directory));
        var catalog = restarted.GetRequiredService<CategoryCatalog>();
        Assert.DoesNotContain(catalog.Categories, category => category.Id == categoryId);

        var restored = restarted.GetRequiredService<ChannelLibrary>().Single(channel => channel.Id == channelId);
        Assert.Equal(BuiltInCategories.ScienceId, restored.CategoryId);
    }

    [AvaloniaFact]
    public async Task The_main_flows_run_under_the_ui_thread_guard()
    {
        using var directory = new TempDirectory();
        using var services = CompositionRoot.Build(Options(directory));
        var manager = services.GetRequiredService<ChannelManager>();
        var categories = services.GetRequiredService<CategoryManager>();

        UiThreadDiagnostics.Enable(Avalonia.Threading.Dispatcher.UIThread.CheckAccess);
        try
        {
            var first = await manager.CreateAsync(new ChannelDraft
            {
                Name = "First",
                Url = "https://www.youtube.com/@first",
            });
            var second = await manager.CreateAsync(new ChannelDraft
            {
                Name = "Second",
                Url = "https://www.youtube.com/@second",
            });
            Assert.True(first.IsSuccess);
            Assert.True(second.IsSuccess);

            var updated = await manager.UpdateAsync(first.Channel!.Id, new ChannelDraft
            {
                Name = "First edited",
                Url = "https://www.youtube.com/@first",
            });
            Assert.True(updated.IsSuccess);

            Assert.True(manager.ToggleFavorite(second.Channel!.Id).IsSuccess);
            Assert.True(manager.Reorder(
                second.Channel.Id,
                first.Channel.Id,
                placeAfter: false,
                new[] { first.Channel.Id, second.Channel.Id }).IsSuccess);

            var category = categories.Create(new CategoryDraft
            {
                BaseName = "Guard",
                Icon = "tag",
                Color = "#123456",
            });
            Assert.True(category.IsValid);
            Assert.True(manager.ChangeCategory(first.Channel.Id, BuiltInCategories.ScienceId).IsSuccess);

            await manager.FlushAsync();
            await categories.FlushAsync();
        }
        finally
        {
            UiThreadDiagnostics.Disable();
        }
    }
}
