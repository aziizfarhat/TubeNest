using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Hosts the import preview and report dialogs in the headless Avalonia application so the XAML
/// compiles, the localization extension resolves, and the bindings reach their view models.
/// </summary>
public class LibraryDialogTests
{
    private static LocalizationService PrepareLocalization()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        return localization;
    }

    private static LibraryArchivePackage CreatePackage(
        IEnumerable<Channel> channels,
        CategoryDocument? categories = null,
        LibraryArchiveSettingsDocument? settings = null,
        IReadOnlyList<LibraryArchiveWarning>? warnings = null)
    {
        var list = channels.ToList();
        var staging = Path.Combine(
            Path.GetTempPath(),
            "TubeNest.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);

        return new LibraryArchivePackage(
            LibraryArchiveTestSupport.Manifest(list.Count),
            list,
            categories ?? new CategoryDocument(),
            settings,
            new Dictionary<string, string>(),
            warnings ?? Array.Empty<LibraryArchiveWarning>(),
            staging);
    }

    [AvaloniaFact]
    public void The_preview_dialog_binds_its_pickers_and_gates_replace_mode()
    {
        var localization = PrepareLocalization();
        using var harness = new LibraryTestHarness();
        using var package = CreatePackage(new[] { LibraryArchiveTestSupport.Channel("Alpha") });
        var viewModel = new ImportPreviewViewModel(localization, harness.Transfer, package);

        var dialog = new ImportPreviewDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Import library", dialog.Title);

        var modePicker = dialog.FindControl<ComboBox>("ModePicker");
        Assert.NotNull(modePicker);
        Assert.Same(viewModel.Modes, modePicker!.ItemsSource);
        Assert.Same(viewModel.SelectedMode, modePicker.SelectedItem);

        var importButton = dialog.FindControl<Button>("ImportButton");
        Assert.NotNull(importButton);
        Assert.True(importButton!.IsEnabled);

        var replace = viewModel.Modes.Single(option => option.Mode == LibraryImportMode.Replace);
        viewModel.SelectedMode = replace;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(replace, modePicker.SelectedItem);
        Assert.False(importButton.IsEnabled);
        var warningPanel = dialog.FindControl<Border>("ReplaceWarningPanel");
        Assert.NotNull(warningPanel);
        Assert.True(warningPanel!.IsVisible);

        viewModel.ReplaceConfirmed = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(importButton.IsEnabled);

        var appearance = dialog.FindControl<CheckBox>("AppearanceCheckBox");
        Assert.NotNull(appearance);
        viewModel.ImportAppearance = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(appearance!.IsChecked);

        dialog.Close();
    }

    [Fact]
    public void The_preview_recomputes_the_plan_and_only_confirms_a_valid_choice()
    {
        var localization = PrepareLocalization();
        var existing = LibraryArchiveTestSupport.Channel("Existing", sortOrder: 0);
        using var harness = new LibraryTestHarness(new[] { existing });

        var duplicate = LibraryArchiveTestSupport.Channel(
            "Imported",
            channelId: null,
            url: existing.Url);
        using var package = CreatePackage(new[] { duplicate });

        var viewModel = new ImportPreviewViewModel(localization, harness.Transfer, package);

        Assert.Equal(1, viewModel.Plan.SkippedDuplicates);
        Assert.True(viewModel.CanImport);

        viewModel.SelectedStrategy = viewModel.Strategies.Single(option =>
            option.Strategy == LibraryDuplicateStrategy.ReplaceWithImported);
        Assert.Equal(1, viewModel.Plan.ReplacedDuplicates);

        LibraryImportPlan? confirmed = null;
        viewModel.CloseRequested += (_, plan) => confirmed = plan;

        viewModel.ConfirmCommand.Execute(null);
        Assert.NotNull(confirmed);
        Assert.Equal(LibraryDuplicateStrategy.ReplaceWithImported, confirmed!.Options.DuplicateStrategy);

        confirmed = null;
        var replace = viewModel.Modes.Single(option => option.Mode == LibraryImportMode.Replace);
        viewModel.SelectedMode = replace;
        Assert.False(viewModel.CanImport);

        viewModel.ConfirmCommand.Execute(null);
        Assert.Null(confirmed);

        viewModel.ReplaceConfirmed = true;
        viewModel.ConfirmCommand.Execute(null);
        Assert.NotNull(confirmed);
        Assert.Equal(LibraryImportMode.Replace, confirmed!.Options.Mode);

        confirmed = null;
        viewModel.CancelCommand.Execute(null);
        Assert.Null(confirmed);

        Assert.Equal("Existing", Assert.Single(harness.Library).Name);
        Assert.Empty(harness.Backups.List());
    }

    [AvaloniaFact]
    public void The_report_dialog_shows_the_counts_names_warnings_and_backup()
    {
        var localization = PrepareLocalization();
        var report = new LibraryImportReport(
            LibraryImportMode.Merge,
            ImportedChannels: 2,
            SkippedDuplicates: 1,
            ReplacedDuplicates: 0,
            ConflictingChannels: 0,
            FailedChannels: 0,
            ImportedCustomCategories: 1,
            MappedCategories: 0,
            AvatarsImported: 1,
            AvatarsSkipped: 0,
            SkippedChannelNames: new[] { "Already there" },
            FailedChannelNames: new[] { "Broken record" },
            Warnings: new[]
            {
                new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.MissingAvatar,
                    "avatars/missing.png"),
            },
            BackupPath: Path.Combine("backups", "tubenest-backup.zip"));

        var viewModel = new ImportReportViewModel(localization, report);
        var dialog = new ImportReportDialog(viewModel);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Same(viewModel, dialog.DataContext);
        Assert.Equal("Import report", dialog.Title);
        Assert.Equal("Merge with my library", viewModel.ModeText);
        Assert.Equal(2, viewModel.ImportedChannels);
        Assert.Equal(1, viewModel.SkippedDuplicates);
        Assert.Equal(1, viewModel.AvatarsImported);
        Assert.Equal("Already there", Assert.Single(viewModel.SkippedChannelNames));
        Assert.Equal("Broken record", Assert.Single(viewModel.FailedChannelNames));
        Assert.True(viewModel.HasSkipped);
        Assert.True(viewModel.HasFailed);
        Assert.True(viewModel.HasWarnings);

        var skippedPanel = dialog.FindControl<StackPanel>("SkippedPanel");
        var failedPanel = dialog.FindControl<StackPanel>("FailedPanel");
        var warningsPanel = dialog.FindControl<StackPanel>("WarningsPanel");
        Assert.NotNull(skippedPanel);
        Assert.NotNull(failedPanel);
        Assert.NotNull(warningsPanel);
        Assert.True(skippedPanel!.IsVisible);
        Assert.True(failedPanel!.IsVisible);
        Assert.True(warningsPanel!.IsVisible);

        dialog.Close();
    }
}
