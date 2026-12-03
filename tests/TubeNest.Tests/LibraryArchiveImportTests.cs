using System.IO.Compression;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class LibraryArchiveImportTests
{
    private static IReadOnlyList<Category> BuiltInsWith(params Category[] custom) =>
        BuiltInCategories.Create().Concat(custom).ToList();

    private static LibraryImportOptions Options(
        LibraryImportMode mode = LibraryImportMode.Merge,
        LibraryDuplicateStrategy strategy = LibraryDuplicateStrategy.KeepExisting,
        bool appearance = false) => new(mode, strategy, appearance);

    private static LibraryArchiveSettingsDocument DarkAppearance() => new()
    {
        Theme = nameof(AppTheme.Dark),
        AccentColor = "#112233",
        DefaultView = nameof(LibraryViewMode.List),
        CardSize = nameof(CardSize.Large),
        SortOption = nameof(ChannelSortOption.NameAscending),
        CategorySort = nameof(CategorySortOption.NameDescending),
    };

    [Fact]
    public async Task A_round_trip_into_an_empty_profile_restores_channels_categories_and_order()
    {
        var custom = LibraryArchiveTestSupport.CustomCategory("custom-photo", "Photography");
        var alpha = LibraryArchiveTestSupport.Channel(
            "Alpha",
            channelId: "UCAAAAAAAAAAAAAAAAAAAAAA",
            categoryId: "custom-photo",
            sortOrder: 0);
        var beta = LibraryArchiveTestSupport.Channel(
            "Beta",
            categoryId: BuiltInCategories.GamingId,
            sortOrder: 1);

        using var source = new LibraryTestHarness(
            new[] { alpha, beta },
            BuiltInsWith(custom),
            new AppSettings { Theme = AppTheme.Dark, AccentColor = "#112233" });

        var archivePath = source.ArchivePath();
        await source.Exporter.ExportAsync(archivePath, cancellationToken: TestContext.Current.CancellationToken);

        using var target = new LibraryTestHarness();
        using var package = await target.Reader.ReadAsync(
            archivePath,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = target.Planner.Plan(package, Options());
        var report = await target.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "Alpha", "Beta" }, target.Library.Select(channel => channel.Name));
        Assert.Equal(new[] { alpha.Id, beta.Id }, target.Library.Select(channel => channel.Id));
        Assert.Equal("custom-photo", target.Library[0].CategoryId);
        Assert.Equal(BuiltInCategories.GamingId, target.Library[1].CategoryId);
        Assert.Equal(new[] { 0, 1 }, target.Library.Select(channel => channel.SortOrder));

        Assert.Equal(
            source.Catalog.Categories.Select(category => category.Id),
            target.Catalog.Categories.Select(category => category.Id));
        Assert.Contains(
            target.Catalog.Categories,
            category => category.Id == "custom-photo" && category.BaseName == "Photography");

        Assert.Equal(2, report.ImportedChannels);
        Assert.Equal(0, report.SkippedDuplicates);
        Assert.Equal(1, report.ImportedCustomCategories);
        Assert.True(File.Exists(report.BackupPath));

        var persisted = target.ChannelStore.Load();
        Assert.NotNull(persisted);
        Assert.Equal(new[] { "Alpha", "Beta" }, persisted!.Select(channel => channel.Name));
        var categories = target.CategoryStore.Load();
        Assert.NotNull(categories);
        Assert.Contains("custom-photo", categories!.CategoryOrder);
    }

    [Fact]
    public async Task Merge_keeps_the_existing_channel_when_the_channel_id_matches()
    {
        var existing = LibraryArchiveTestSupport.Channel(
            "Existing",
            channelId: "UCAAAAAAAAAAAAAAAAAAAAAA",
            url: "https://www.youtube.com/@existing",
            sortOrder: 0);

        using var harness = new LibraryTestHarness(new[] { existing });
        var archiveChannel = LibraryArchiveTestSupport.Channel(
            "Imported",
            channelId: "UCAAAAAAAAAAAAAAAAAAAAAA",
            url: "https://www.youtube.com/@different");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { archiveChannel });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var keep = harness.Planner.Plan(package, Options());
        Assert.Equal("Existing", Assert.Single(keep.FinalChannels).Name);
        Assert.Equal(1, keep.SkippedDuplicates);
        Assert.Equal(0, keep.ReplacedDuplicates);
        Assert.Equal(new[] { "Imported" }, keep.SkippedChannelNames);

        var replace = harness.Planner.Plan(
            package,
            Options(strategy: LibraryDuplicateStrategy.ReplaceWithImported));
        var replaced = Assert.Single(replace.FinalChannels);
        Assert.Equal("Imported", replaced.Name);
        Assert.Equal(existing.Id, replaced.Id);
        Assert.Equal(existing.SortOrder, replaced.SortOrder);
        Assert.Equal(1, replace.ReplacedDuplicates);
        Assert.Equal(0, replace.SkippedDuplicates);
    }

    [Fact]
    public async Task Merge_matches_duplicates_by_normalized_url_when_no_channel_id_exists()
    {
        var existing = LibraryArchiveTestSupport.Channel(
            "Existing",
            url: "https://www.youtube.com/@same");

        using var harness = new LibraryTestHarness(new[] { existing });
        var archiveChannel = LibraryArchiveTestSupport.Channel(
            "Imported",
            url: "https://www.youtube.com/@same/videos");

        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { archiveChannel });
        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        Assert.Equal("Existing", Assert.Single(plan.FinalChannels).Name);
        Assert.Equal(1, plan.SkippedDuplicates);
    }

    [Fact]
    public async Task Replace_mode_replaces_channels_and_categories()
    {
        var oldCategory = LibraryArchiveTestSupport.CustomCategory("custom-old", "Old topic");
        var oldChannel = LibraryArchiveTestSupport.Channel(
            "Old channel",
            categoryId: "custom-old",
            sortOrder: 0);

        using var harness = new LibraryTestHarness(
            new[] { oldChannel },
            BuiltInsWith(oldCategory));

        var newCategory = LibraryArchiveTestSupport.CustomCategory("custom-new", "New topic");
        var newChannel = LibraryArchiveTestSupport.Channel(
            "New channel",
            categoryId: "custom-new");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { newChannel },
            LibraryArchiveTestSupport.CategoriesWith(newCategory));

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options(LibraryImportMode.Replace));

        Assert.Equal("New channel", Assert.Single(plan.FinalChannels).Name);
        Assert.Equal("custom-new", plan.FinalChannels[0].CategoryId);
        Assert.DoesNotContain(plan.FinalCategories, category => category.Id == "custom-old");
        Assert.Contains(plan.FinalCategories, category => category.Id == "custom-new");
        Assert.Equal(1, plan.ImportedChannels);
    }

    [Fact]
    public async Task Custom_categories_are_matched_by_base_name_instead_of_duplicated()
    {
        var current = LibraryArchiveTestSupport.CustomCategory("custom-a", "Photography");
        using var harness = new LibraryTestHarness(categories: BuiltInsWith(current));

        var imported = LibraryArchiveTestSupport.CustomCategory("custom-b", "Photography");
        var channel = LibraryArchiveTestSupport.Channel("Photos", categoryId: "custom-b");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { channel },
            LibraryArchiveTestSupport.CategoriesWith(imported));

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        Assert.Equal(0, plan.ImportedCustomCategories);
        Assert.Equal(1, plan.MappedCategories);
        Assert.DoesNotContain(plan.FinalCategories, category => category.Id == "custom-b");
        Assert.Equal("custom-a", Assert.Single(plan.FinalChannels).CategoryId);
    }

    [Fact]
    public async Task An_unknown_category_reference_becomes_uncategorized_with_a_warning()
    {
        using var harness = new LibraryTestHarness();
        var channel = LibraryArchiveTestSupport.Channel("Orphan", categoryId: "ghost-category");

        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { channel });
        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        Assert.Null(Assert.Single(plan.FinalChannels).CategoryId);
        Assert.Equal(1, plan.UnknownCategoryReferences);
        Assert.Contains(
            plan.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.UnknownBuiltInCategory &&
                       warning.Detail == "ghost-category");
    }

    [Fact]
    public async Task An_archive_from_a_previous_version_without_the_new_built_ins_still_imports()
    {
        using var harness = new LibraryTestHarness();
        var channel = LibraryArchiveTestSupport.Channel(
            "Old channel",
            categoryId: BuiltInCategories.GamingId);

        // The archive predates the 15 appended built-ins: its stored order contains only the
        // original 20. Import must keep working and the current catalog must fill the gap.
        var previousVersion = new TubeNest.Persistence.CategoryDocument
        {
            CategoryOrder = BuiltInCategories.Create()
                .Take(20)
                .Select(category => category.Id)
                .ToList(),
        };

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { channel },
            previousVersion);

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        Assert.Equal(BuiltInCategories.GamingId, Assert.Single(plan.FinalChannels).CategoryId);
        Assert.Equal(0, plan.UnknownCategoryReferences);
        Assert.DoesNotContain(
            plan.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.UnknownBuiltInCategory);
        Assert.Equal(35, plan.FinalCategories.Count(category => category.IsBuiltIn));
    }

    [Fact]
    public async Task New_channels_are_appended_after_the_current_rank_in_archive_order()
    {
        var existingA = LibraryArchiveTestSupport.Channel("Existing A", sortOrder: 0);
        var existingB = LibraryArchiveTestSupport.Channel("Existing B", sortOrder: 1);

        using var harness = new LibraryTestHarness(new[] { existingA, existingB });

        var imported = new[]
        {
            LibraryArchiveTestSupport.Channel("Imported P", sortOrder: 0),
            LibraryArchiveTestSupport.Channel("Imported Q", sortOrder: 1),
            LibraryArchiveTestSupport.Channel("Imported R", sortOrder: 2),
        };

        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), imported);
        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        Assert.Equal(
            new[] { "Existing A", "Existing B", "Imported P", "Imported Q", "Imported R" },
            plan.FinalChannels.Select(channel => channel.Name));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, plan.FinalChannels.Select(channel => channel.SortOrder));
    }

    [Fact]
    public async Task Planning_never_changes_the_library_catalog_settings_or_backups()
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        var custom = LibraryArchiveTestSupport.CustomCategory("custom-a", "Photography");
        var settings = new AppSettings { Theme = AppTheme.Light, AccentColor = "#445566" };

        using var harness = new LibraryTestHarness(
            new[] { existing },
            BuiltInsWith(custom),
            settings);

        var importedCategory = LibraryArchiveTestSupport.CustomCategory("custom-b", "Science fiction");
        var importedChannel = LibraryArchiveTestSupport.Channel(
            "Imported",
            categoryId: "custom-b");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { importedChannel },
            LibraryArchiveTestSupport.CategoriesWith(importedCategory));

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var beforeNames = harness.Library.Select(channel => channel.Name).ToList();
        var beforeCategories = harness.Catalog.Categories.Select(category => category.Id).ToList();

        var first = harness.Planner.Plan(package, Options());
        var second = harness.Planner.Plan(package, Options());

        Assert.Equal(beforeNames, harness.Library.Select(channel => channel.Name));
        Assert.Equal(beforeCategories, harness.Catalog.Categories.Select(category => category.Id));
        Assert.Equal(settings, harness.Settings.Current);
        Assert.Empty(harness.Backups.List());
        Assert.Equal(first.FinalChannels.Count, second.FinalChannels.Count);
        Assert.Contains(first.FinalChannels, channel => channel.Name == "Imported");
    }

    [Fact]
    public async Task Appearance_is_only_imported_when_requested_and_view_settings_only_on_replace()
    {
        var current = new AppSettings
        {
            Theme = AppTheme.Light,
            AccentColor = "#445566",
            DefaultView = LibraryViewMode.Grid,
            CardSize = CardSize.Small,
            SortOption = ChannelSortOption.DateAddedOldest,
        };

        using var harness = new LibraryTestHarness(settings: current);
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") },
            settings: DarkAppearance());

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var mergeWithout = harness.Planner.Plan(package, Options());
        Assert.Equal(current, mergeWithout.FinalSettings);

        var mergeWith = harness.Planner.Plan(package, Options(appearance: true));
        Assert.Equal(AppTheme.Dark, mergeWith.FinalSettings.Theme);
        Assert.Equal("#112233", mergeWith.FinalSettings.AccentColor);
        Assert.Equal(LibraryViewMode.Grid, mergeWith.FinalSettings.DefaultView);
        Assert.Equal(CardSize.Small, mergeWith.FinalSettings.CardSize);
        Assert.Equal(ChannelSortOption.DateAddedOldest, mergeWith.FinalSettings.SortOption);
        Assert.Equal(CategorySortOption.Personalized, mergeWith.FinalSettings.CategorySort);

        var replaceWithout = harness.Planner.Plan(package, Options(LibraryImportMode.Replace));
        Assert.Equal(current, replaceWithout.FinalSettings);

        var replaceWith = harness.Planner.Plan(
            package,
            Options(LibraryImportMode.Replace, appearance: true));
        Assert.Equal(AppTheme.Dark, replaceWith.FinalSettings.Theme);
        Assert.Equal("#112233", replaceWith.FinalSettings.AccentColor);
        Assert.Equal(LibraryViewMode.List, replaceWith.FinalSettings.DefaultView);
        Assert.Equal(CardSize.Large, replaceWith.FinalSettings.CardSize);
        Assert.Equal(ChannelSortOption.NameAscending, replaceWith.FinalSettings.SortOption);
        Assert.Equal(CategorySortOption.NameDescending, replaceWith.FinalSettings.CategorySort);
    }

    [Fact]
    public async Task Importing_avatars_copies_them_under_new_safe_names()
    {
        var sourceChannel = LibraryArchiveTestSupport.Channel(
            "With avatar",
            thumbnailPath: "avatars/source.png");

        using var source = new LibraryTestHarness(new[] { sourceChannel });
        Directory.CreateDirectory(source.Avatars.AvatarDirectory);
        File.WriteAllBytes(
            Path.Combine(source.Avatars.AvatarDirectory, "source.png"),
            LibraryArchiveTestSupport.PngBytes);

        var archivePath = source.ArchivePath();
        await source.Exporter.ExportAsync(archivePath, cancellationToken: TestContext.Current.CancellationToken);

        using var target = new LibraryTestHarness();
        using var package = await target.Reader.ReadAsync(
            archivePath,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = target.Planner.Plan(package, Options());
        var report = await target.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        var imported = Assert.Single(target.Library);
        Assert.NotNull(imported.ThumbnailPath);
        Assert.StartsWith(AvatarCache.FolderName + "/", imported.ThumbnailPath);
        Assert.False(Path.IsPathRooted(imported.ThumbnailPath));

        var absolute = target.Avatars.Resolve(imported.ThumbnailPath);
        Assert.NotNull(absolute);
        Assert.True(File.Exists(absolute));
        Assert.Equal(LibraryArchiveTestSupport.PngBytes, File.ReadAllBytes(absolute!));

        Assert.Equal(1, report.AvatarsImported);
        Assert.Equal(0, report.AvatarsSkipped);
    }

    [Fact]
    public async Task A_missing_avatar_is_reported_and_does_not_block_the_channel()
    {
        using var harness = new LibraryTestHarness();
        var channel = LibraryArchiveTestSupport.Channel(
            "No avatar",
            thumbnailPath: "avatars/missing.png");

        var path = LibraryArchiveTestSupport.WriteArchive(harness.ArchivePath(), new[] { channel });
        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        var plan = harness.Planner.Plan(package, Options());

        var planned = Assert.Single(plan.FinalChannels);
        Assert.Null(planned.ThumbnailPath);
        Assert.Equal(1, plan.AvatarsSkipped);
        Assert.Contains(
            plan.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.MissingAvatar &&
                       warning.Detail == "avatars/missing.png");
    }

    [Fact]
    public async Task An_invalid_avatar_is_rejected_by_the_reader_and_reported()
    {
        using var harness = new LibraryTestHarness();
        var channel = LibraryArchiveTestSupport.Channel(
            "Bad avatar",
            thumbnailPath: "avatars/bad.png");

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { channel },
            avatars: new Dictionary<string, byte[]> { ["bad.png"] = new byte[] { 1, 2, 3, 4 } });

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(package.AvatarFiles);
        Assert.Contains(
            package.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.InvalidAvatar);

        var plan = harness.Planner.Plan(package, Options());
        Assert.Equal(1, plan.AvatarsSkipped);
    }

    [Fact]
    public async Task Applying_an_import_never_reads_or_writes_the_secrets_file()
    {
        using var source = new LibraryTestHarness();
        File.WriteAllText(source.Paths.SecretsFile, "{\"youTubeApiKey\":\"SOURCE-KEY\"}");
        var archivePath = source.ArchivePath();
        await source.Exporter.ExportAsync(archivePath, cancellationToken: TestContext.Current.CancellationToken);

        using var target = new LibraryTestHarness();
        const string targetKey = "TARGET-KEY-MUST-STAY";
        var secretsContent = $"{{\"youTubeApiKey\":\"{targetKey}\"}}";
        File.WriteAllText(target.Paths.SecretsFile, secretsContent);

        using var package = await target.Reader.ReadAsync(
            archivePath,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = target.Planner.Plan(package, Options());
        var report = await target.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(secretsContent, File.ReadAllText(target.Paths.SecretsFile));
        Assert.True(File.Exists(report.BackupPath));
        Assert.False(LibraryArchiveTestSupport.ArchiveContainsText(report.BackupPath, targetKey));
    }

    [Fact]
    public async Task Applying_appearance_updates_an_open_settings_dialog()
    {
        using var harness = new LibraryTestHarness();
        var settings = new SettingsViewModel(
            TestData.CreateLocalization(),
            harness.Theme,
            harness.Accent,
            harness.Settings,
            new InMemorySecretsStore(),
            new FakeYouTubeService());

        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") },
            settings: DarkAppearance());

        using var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        var plan = harness.Planner.Plan(package, Options(appearance: true));
        await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(AppTheme.Dark, settings.SelectedTheme?.Theme);
        Assert.Equal("#112233", settings.AccentHexInput);
        Assert.True(settings.IsCustomAccentSelected);
        Assert.All(settings.AccentPresets, option => Assert.False(option.IsSelected));
    }
}
