using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Library;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Regression coverage for the Phase 8 import defects: appearance imports, invalid appearance
/// values, the UI-thread boundary and a rollback that must never depend on the failed store.
/// </summary>
public class LibraryImportSafetyTests
{
    private static LibraryArchiveSettingsDocument Appearance(
        string? theme = "Dark",
        string? accent = "#112233",
        string? view = "List",
        string? cardSize = "Large",
        string? sort = "NameAscending") => new()
    {
        Theme = theme,
        AccentColor = accent,
        DefaultView = view,
        CardSize = cardSize,
        SortOption = sort,
    };

    private static async Task<(LibraryArchivePackage Package, LibraryImportPlan Plan)> PrepareAsync(
        LibraryTestHarness harness,
        LibraryImportOptions options,
        LibraryArchiveSettingsDocument? appearance = null,
        string fileName = "import.zip")
    {
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(fileName),
            new[] { LibraryArchiveTestSupport.Channel("Imported", sortOrder: 0) },
            settings: appearance);

        var package = await harness.Reader.ReadAsync(
            path,
            cancellationToken: TestContext.Current.CancellationToken);
        return (package, harness.Planner.Plan(package, options));
    }

    [Theory]
    [InlineData(LibraryImportMode.Merge)]
    [InlineData(LibraryImportMode.Replace)]
    public async Task Appearance_is_applied_live_persisted_and_survives_restart(LibraryImportMode mode)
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
        var (package, plan) = await PrepareAsync(
            harness,
            new LibraryImportOptions(mode, LibraryDuplicateStrategy.KeepExisting, ImportAppearance: true),
            Appearance());
        using var _ = package;

        var report = await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, report.ImportedChannels);
        Assert.Equal(AppTheme.Dark, harness.Theme.Current);
        Assert.Equal("#112233", harness.Accent.Current);
        Assert.Equal(AppTheme.Dark, harness.Settings.Current.Theme);
        Assert.Equal("#112233", harness.Settings.Current.AccentColor);

        var persisted = new SettingsStore(harness.Paths.SettingsFile).Load();
        Assert.Equal(AppTheme.Dark, persisted.Theme);
        Assert.Equal("#112233", persisted.AccentColor);

        // A fresh service reading the same file models the next application start.
        var restarted = new SettingsService(new SettingsStore(harness.Paths.SettingsFile));
        Assert.Equal(AppTheme.Dark, restarted.Current.Theme);
        Assert.Equal("#112233", restarted.Current.AccentColor);

        if (mode == LibraryImportMode.Replace)
        {
            Assert.Equal(LibraryViewMode.List, persisted.DefaultView);
            Assert.Equal(CardSize.Large, persisted.CardSize);
            Assert.Equal(ChannelSortOption.NameAscending, persisted.SortOption);
        }
        else
        {
            Assert.Equal(LibraryViewMode.Grid, persisted.DefaultView);
            Assert.Equal(CardSize.Small, persisted.CardSize);
            Assert.Equal(ChannelSortOption.DateAddedOldest, persisted.SortOption);
        }
    }

    [Fact]
    public async Task Invalid_appearance_values_are_kept_out_with_a_warning()
    {
        var current = new AppSettings { Theme = AppTheme.Light, AccentColor = "#445566" };
        using var harness = new LibraryTestHarness(settings: current);
        var (package, plan) = await PrepareAsync(
            harness,
            new LibraryImportOptions(
                LibraryImportMode.Replace,
                LibraryDuplicateStrategy.KeepExisting,
                ImportAppearance: true),
            Appearance(theme: "Neon", accent: "not-a-color", view: "Diagonal", cardSize: "Huge", sort: "Random"));
        using var _ = package;

        Assert.Equal(AppTheme.Light, plan.FinalSettings.Theme);
        Assert.Equal("#445566", plan.FinalSettings.AccentColor);
        Assert.Equal(LibraryViewMode.Grid, plan.FinalSettings.DefaultView);

        var invalid = plan.Warnings
            .Where(warning => warning.Code == LibraryArchiveWarningCode.InvalidAppearance)
            .Select(warning => warning.Detail)
            .ToArray();
        Assert.Contains("theme", invalid);
        Assert.Contains("accent", invalid);
        Assert.Contains("defaultView", invalid);
        Assert.Contains("cardSize", invalid);
        Assert.Contains("sortOption", invalid);

        var report = await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(AppTheme.Light, harness.Theme.Current);
        Assert.Equal("#445566", harness.Accent.Current);
        Assert.Equal(current, harness.Settings.Current);
        Assert.Equal(current, new SettingsStore(harness.Paths.SettingsFile).Load());
        Assert.Contains(
            report.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.InvalidAppearance);
    }

    [Fact]
    public async Task An_invalid_settings_json_is_rejected_without_crashing()
    {
        using var harness = new LibraryTestHarness();
        var path = harness.ArchivePath("invalid-settings.zip");
        var channel = LibraryArchiveTestSupport.Channel("Imported");

        LibraryArchiveTestSupport.WriteZip(path, archive =>
        {
            LibraryArchiveTestSupport.WriteJson(
                archive,
                LibraryArchiveFormat.ManifestEntry,
                LibraryArchiveTestSupport.Manifest(channelCount: 1));
            LibraryArchiveTestSupport.WriteJson(
                archive,
                LibraryArchiveFormat.ChannelsEntry,
                new ChannelDocument { SchemaVersion = ChannelStore.CurrentSchemaVersion, Channels = new List<Channel> { channel } });
            LibraryArchiveTestSupport.WriteText(
                archive,
                LibraryArchiveFormat.SettingsEntry,
                "{ this is not json");
        });

        var error = await Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Reader.ReadAsync(path, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(LibraryArchiveError.InvalidJson, error.Error);
        Assert.Empty(harness.Library);
    }

    public enum ApplyStep
    {
        Categories,
        Channels,
        Settings,
    }

    [Theory]
    [InlineData(ApplyStep.Categories)]
    [InlineData(ApplyStep.Channels)]
    [InlineData(ApplyStep.Settings)]
    public async Task A_failure_at_each_write_restores_the_exact_profile(ApplyStep step)
    {
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        var custom = LibraryArchiveTestSupport.CustomCategory("custom-photo", "Photography");
        var settings = new AppSettings
        {
            Theme = AppTheme.Light,
            AccentColor = "#445566",
            DefaultView = LibraryViewMode.Grid,
            CardSize = CardSize.Small,
            SortOption = ChannelSortOption.DateAddedOldest,
        };

        var failingCategory = new FakeCategoryStore
        {
            SaveOverride = _ => throw new IOException("category failure"),
        };
        var failingChannel = new FakeChannelStore
        {
            SaveOverride = _ => throw new IOException("channel failure"),
        };
        var failingSettings = new FakeSettingsStore
        {
            SaveOverride = _ => throw new IOException("settings failure"),
        };

        using var harness = new LibraryTestHarness(
            new[] { existing },
            BuiltInCategories.Create().Append(custom).ToList(),
            settings,
            channelStore: step == ApplyStep.Channels ? failingChannel : null,
            categoryStore: step == ApplyStep.Categories ? failingCategory : null,
            settingsStore: step == ApplyStep.Settings ? failingSettings : null);

        await PreWriteProfileAsync(harness, settings);
        var beforeNames = harness.Library.Select(channel => channel.Name).ToArray();
        var beforeCategories = harness.Catalog.Categories.Select(category => category.Id).ToArray();

        var (package, plan) = await PrepareAsync(
            harness,
            LibraryImportOptions.Default,
            fileName: "failure.zip");
        using var _ = package;

        var error = await Assert.ThrowsAsync<LibraryArchiveException>(() =>
            harness.Applier.ApplyAsync(
                package,
                plan,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(LibraryArchiveError.ApplyFailed, error.Error);
        Assert.True(File.Exists(error.BackupPath));

        Assert.Equal(beforeNames, harness.Library.Select(channel => channel.Name));
        Assert.Equal(beforeCategories, harness.Catalog.Categories.Select(category => category.Id));
        Assert.Equal(settings, harness.Settings.Current);
        Assert.Equal(AppTheme.Light, harness.Theme.Current);
        Assert.Equal("#445566", harness.Accent.Current);

        Assert.Equal(beforeNames, new ChannelStore(harness.Paths.ChannelsFile).Load()!.Select(channel => channel.Name));
        Assert.Equal(beforeCategories, new CategoryStore(harness.Paths.CategoriesFile).Load()!.CategoryOrder);
        Assert.Equal(settings, new SettingsStore(harness.Paths.SettingsFile).Load());
    }

    [Fact]
    public async Task A_live_appearance_failure_does_not_roll_back_the_import()
    {
        using var harness = new LibraryTestHarness(
            theme: new ThemeService(new ThrowingThemeApplier()));
        var (package, plan) = await PrepareAsync(
            harness,
            new LibraryImportOptions(
                LibraryImportMode.Merge,
                LibraryDuplicateStrategy.KeepExisting,
                ImportAppearance: true),
            Appearance());
        using var _ = package;

        var report = await harness.Applier.ApplyAsync(
            package,
            plan,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, report.ImportedChannels);
        Assert.Equal("Imported", Assert.Single(harness.Library).Name);
        Assert.Contains(
            report.Warnings,
            warning => warning.Code == LibraryArchiveWarningCode.AppearanceNotApplied);
        Assert.Equal(AppTheme.Dark, new SettingsStore(harness.Paths.SettingsFile).Load().Theme);
    }

    [Fact]
    public async Task A_failed_import_is_caught_and_logged_by_the_view_model()
    {
        var localization = TestData.CreateLocalization();
        var failingChannel = new FakeChannelStore
        {
            SaveOverride = _ => throw new IOException("channel failure"),
        };
        using var harness = new LibraryTestHarness(channelStore: failingChannel);
        var (package, plan) = await PrepareAsync(harness, LibraryImportOptions.Default);
        using var _ = package;

        AppLog.Initialize(harness.DataDirectory);
        try
        {
            var viewModel = new LibraryTransferViewModel(harness.Transfer, localization);
            var report = await viewModel.ApplyAsync(package, plan);

            Assert.Null(report);
            Assert.True(viewModel.HasError);
            Assert.False(viewModel.IsBusy);
            Assert.StartsWith(localization.Get("Library.Error.ApplyFailed"), viewModel.ErrorMessage, StringComparison.Ordinal);

            var log = File.ReadAllText(Path.Combine(harness.DataDirectory, AppLog.FileName));
            Assert.Contains("library-import", log, StringComparison.Ordinal);
            Assert.Contains("channel failure", log, StringComparison.Ordinal);
        }
        finally
        {
            AppLog.Reset();
        }
    }

    [Fact]
    public void A_failed_restore_message_explains_exact_recovery_steps()
    {
        var localization = TestData.CreateLocalization();
        var viewModel = new LibraryTransferViewModel(null, localization);
        var backupPath = Path.Combine("data", "backups", "tubenest-backup.zip");

        viewModel.ShowError(new LibraryArchiveException(LibraryArchiveError.RestoreFailed)
        {
            BackupPath = backupPath,
        });

        Assert.True(viewModel.HasError);
        Assert.Contains("Import", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("Replace", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("unchecked", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains(backupPath, viewModel.ErrorMessage, StringComparison.Ordinal);

        localization.SetLanguage("fr");
        viewModel.ShowError(new LibraryArchiveException(LibraryArchiveError.RestoreFailed)
        {
            BackupPath = backupPath,
        });

        Assert.Contains("Importer", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("Remplacer", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("décochée", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains(backupPath, viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Legacy_backup_folder_is_migrated_without_overwriting()
    {
        using var harness = new LibraryTestHarness();
        var legacyDirectory = Path.Combine(harness.DataDirectory, PersistencePaths.LegacyBackupsFolderName);
        Directory.CreateDirectory(legacyDirectory);
        Directory.CreateDirectory(harness.Paths.BackupsDirectory);

        const string fileName = "tubenest-backup-20260101-000000-000-aaaaaaaa.zip";
        var legacyPath = Path.Combine(legacyDirectory, fileName);
        var existingPath = Path.Combine(harness.Paths.BackupsDirectory, fileName);
        File.WriteAllText(legacyPath, "legacy");
        File.WriteAllText(existingPath, "keep me");

        var service = new LibraryBackupService(harness.Paths, harness.Exporter);
        var backups = service.List();

        Assert.Equal(2, backups.Count);
        Assert.False(File.Exists(legacyPath));
        Assert.True(Directory.Exists(legacyDirectory));
        Assert.Equal("keep me", File.ReadAllText(existingPath));
        Assert.Contains(
            backups,
            backup => backup.FileName.Contains("-legacy-", StringComparison.Ordinal) &&
                      File.ReadAllText(backup.Path) == "legacy");
    }

    private static async Task PreWriteProfileAsync(LibraryTestHarness harness, AppSettings settings)
    {
        await new ChannelStore(harness.Paths.ChannelsFile)
            .SaveAsync(harness.Library.ToList());
        await new CategoryStore(harness.Paths.CategoriesFile)
            .SaveAsync(CategoryDocument.From(harness.Catalog.Categories));
        await new SettingsStore(harness.Paths.SettingsFile)
            .SaveAsync(settings);
    }

    private sealed class ThrowingThemeApplier : IThemeApplier
    {
        private int _calls;

        public void ApplyVariant(Avalonia.Styling.ThemeVariant variant)
        {
            // The harness applies the initial theme once; the import is the failure we want.
            _calls++;
            if (_calls > 1)
            {
                throw new InvalidOperationException("Simulated live theme failure.");
            }
        }
    }
}
