using TubeNest.Services.Library;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class LibraryTransferViewModelTests
{
    [Fact]
    public async Task Export_reports_success_and_creates_the_archive()
    {
        var localization = TestData.CreateLocalization();
        using var harness = new LibraryTestHarness(
            new[] { LibraryArchiveTestSupport.Channel("Alpha") });
        var viewModel = new LibraryTransferViewModel(harness.Transfer, localization);
        var path = harness.ArchivePath();

        var result = await viewModel.ExportAsync(path);

        Assert.NotNull(result);
        Assert.True(File.Exists(path));
        Assert.False(viewModel.HasError);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.IsAvailable);
        Assert.True(viewModel.CanStart);
    }

    [Fact]
    public async Task Reading_a_corrupted_archive_shows_a_localized_error()
    {
        var localization = TestData.CreateLocalization();
        using var harness = new LibraryTestHarness();
        var viewModel = new LibraryTransferViewModel(harness.Transfer, localization);
        var path = harness.ArchivePath("broken.zip");
        File.WriteAllText(path, "not a zip");

        var package = await viewModel.ReadAsync(path);

        Assert.Null(package);
        Assert.True(viewModel.HasError);
        Assert.Equal(localization.Get("Library.Error.NotAZip"), viewModel.ErrorMessage);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task The_backup_picker_lists_existing_backups_and_enables_restore()
    {
        var localization = TestData.CreateLocalization();
        using var harness = new LibraryTestHarness();
        await harness.Backups.CreateAsync(cancellationToken: TestContext.Current.CancellationToken);

        var viewModel = new LibraryTransferViewModel(harness.Transfer, localization);

        Assert.True(viewModel.HasBackups);
        var backup = Assert.Single(viewModel.Backups);
        Assert.False(viewModel.CanRestore);

        viewModel.SelectedBackup = backup;
        Assert.True(viewModel.CanRestore);
        Assert.Equal(harness.Backups.BackupDirectory, viewModel.BackupDirectory);
    }

    [Fact]
    public async Task Applying_an_import_returns_a_report_and_refreshes_the_backup_list()
    {
        var localization = TestData.CreateLocalization();
        using var harness = new LibraryTestHarness();
        var path = LibraryArchiveTestSupport.WriteArchive(
            harness.ArchivePath(),
            new[] { LibraryArchiveTestSupport.Channel("Alpha") });

        var viewModel = new LibraryTransferViewModel(harness.Transfer, localization);
        using var package = await viewModel.ReadAsync(path);
        Assert.NotNull(package);
        Assert.False(viewModel.HasError);

        var plan = harness.Planner.Plan(package!, LibraryImportOptions.Default);
        var report = await viewModel.ApplyAsync(package!, plan);

        Assert.NotNull(report);
        Assert.Equal(1, report!.ImportedChannels);
        Assert.True(File.Exists(report.BackupPath));
        Assert.Single(viewModel.Backups);
        Assert.Equal("Alpha", Assert.Single(harness.Library).Name);
    }

    [Fact]
    public void A_transfer_view_model_without_a_service_is_read_only()
    {
        var localization = TestData.CreateLocalization();
        var viewModel = new LibraryTransferViewModel(null, localization);

        Assert.False(viewModel.IsAvailable);
        Assert.False(viewModel.CanStart);
        Assert.False(viewModel.CanRestore);
        Assert.False(viewModel.HasBackups);
        Assert.Empty(viewModel.Backups);
    }
}
