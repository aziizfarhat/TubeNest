using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Controls;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Icons;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;

namespace TubeNest.Tests;

/// <summary>
/// Right-to-left layout and text-expansion stress tests. The pseudo-language grows every label
/// by about 40% and declares RTL, so one pass proves the sidebar moves to the right, the grid
/// fills from the right, Left/Right follow the visual order, and no dialog overflows at its
/// minimum size.
/// </summary>
public class RtlLayoutTests
{
    private sealed class PseudoShell : IDisposable
    {
        public PseudoShell(params Channel[] channels)
        {
            Localization = PseudoLocalization.CreateService();
            LocalizationHost.Initialize(Localization);
            ViewModel = TestData.CreateViewModel(
                TestData.CreateLibrary(channels),
                localization: Localization);
            Settings = CreateSettings(Localization);
            Window = new MainWindow(ViewModel, Settings)
            {
                Width = 900,
                Height = 640,
            };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public MainWindow Window { get; }

        public MainWindowViewModel ViewModel { get; }

        public SettingsViewModel Settings { get; }

        public LocalizationService Localization { get; }

        public void Dispose()
        {
            Window.Close();
            ViewModel.Dispose();
        }
    }

    private static SettingsViewModel CreateSettings(LocalizationService localization) =>
        new(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());

    private static Border[] Cards(Window window) =>
        window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("channelCard"))
            .ToArray();

    private static void Press(Window window, Key key) =>
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

    [AvaloniaFact]
    public void The_shell_mirrors_the_sidebar_grid_and_arrow_keys_in_right_to_left()
    {
        using var shell = new PseudoShell(
            TestData.CreateChannel("Alpha"),
            TestData.CreateChannel("Beta"));
        var window = shell.Window;

        Assert.Equal(FlowDirection.RightToLeft, window.FlowDirection);

        var brand = window.FindControl<StackPanel>("SidebarBrand");
        Assert.NotNull(brand);
        var brandCentre = brand!.TranslatePoint(new Point(brand.Bounds.Width / 2, 0), window);
        Assert.NotNull(brandCentre);
        Assert.True(
            brandCentre!.Value.X > window.ClientSize.Width / 2,
            $"Sidebar brand centre is {brandCentre.Value.X:0} of {window.ClientSize.Width:0}; it should be on the right.");

        var cards = Cards(window);
        Assert.True(cards.Length >= 2);
        var firstRight = cards[0].TranslatePoint(new Point(0, 0), window);
        var secondRight = cards[1].TranslatePoint(new Point(0, 0), window);
        Assert.NotNull(firstRight);
        Assert.NotNull(secondRight);
        Assert.True(
            firstRight!.Value.X > secondRight!.Value.X,
            "The first channel should be drawn to the right of the second in an RTL grid.");

        // The second card is visually left of the first: Right moves to index 0, Left back to 1.
        Assert.True(cards[1].Focus());
        Press(window, Key.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.True(cards[0].IsFocused);

        Press(window, Key.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(cards[1].IsFocused);
    }

    [AvaloniaFact]
    public void The_channel_open_play_icon_is_not_mirrored_in_right_to_left()
    {
        using var shell = new PseudoShell(TestData.CreateChannel("Alpha"));
        var open = shell.Window.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Classes.Contains("channelOpen"));
        var icon = open.GetVisualDescendants()
            .OfType<AppIcon>()
            .Single();

        Assert.Equal(UiIcons.OpenPlay, icon.IconKey);
        Assert.False(IsEffectivelyMirrored(icon));
    }

    private static bool IsEffectivelyMirrored(Visual visual) =>
        visual.GetSelfAndVisualAncestors().Count(ancestor => ancestor.HasMirrorTransform) % 2 == 1;

    [AvaloniaFact]
    public void Switching_language_mirrors_an_open_window_and_switching_back_restores_it()
    {
        var localization = TestData.CreateLocalization();
        LocalizationHost.Initialize(localization);
        var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(
                TestData.CreateChannel("Alpha"),
                TestData.CreateChannel("Beta")),
            localization: localization);
        var settings = CreateSettings(localization);
        var window = new MainWindow(viewModel, settings)
        {
            Width = 900,
            Height = 640,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
            Assert.False(viewModel.IsRightToLeft);

            localization.SetLanguage("ar");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(FlowDirection.RightToLeft, window.FlowDirection);
            Assert.True(viewModel.IsRightToLeft);

            // The initial-RTL test above proves the mirrored layout; this test proves that an
            // already-open window follows a live switch and returns to LTR.
            localization.SetLanguage("en");
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
            Assert.False(viewModel.IsRightToLeft);
        }
        finally
        {
            window.Close();
            viewModel.Dispose();
        }
    }

    [AvaloniaFact]
    public void The_minimum_shell_does_not_clip_expanded_right_to_left_text()
    {
        using var shell = new PseudoShell(
            TestData.CreateChannel("Alpha with a deliberately long channel name"),
            TestData.CreateChannel("Beta", BuiltInCategories.ArtificialIntelligenceId),
            TestData.CreateChannel("Gamma"),
            TestData.CreateChannel("Delta"));

        shell.Window.Width = shell.Window.MinWidth;
        shell.Window.Height = shell.Window.MinHeight;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(FlowDirection.RightToLeft, shell.Window.FlowDirection);
        AssertNoHorizontalClipping(shell.Window);

        shell.ViewModel.SetListViewCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        AssertNoHorizontalClipping(shell.Window);
    }

    [AvaloniaFact]
    public void Every_dialog_fits_expanded_right_to_left_text_at_its_minimum_size()
    {
        var localization = PseudoLocalization.CreateService();
        LocalizationHost.Initialize(localization);
        using var temp = new TempDirectory();
        using var harness = new LibraryTestHarness();
        using var package = CreatePackage(LibraryArchiveTestSupport.Channel("Alpha"));

        var custom = new Category
        {
            Id = "custom-photography",
            BaseName = "Photography",
            Icon = "tag",
            Color = "#112233",
        };
        var catalog = TestData.CreateCatalog();
        catalog.Add(custom);

        var options = new[]
        {
            new ChannelCategoryOption(null, localization.Get("Nav.Uncategorized")),
            new ChannelCategoryOption(BuiltInCategories.ScienceId, "Science"),
        };

        var refresh = new ChannelRefreshPreview(
            Guid.NewGuid(),
            "Deep Field",
            new ChannelMetadata { Name = "A much longer refreshed name" },
            new[]
            {
                new ChannelRefreshFieldChange(ChannelRefreshField.Name, "Old name", "A much longer refreshed name"),
                new ChannelRefreshFieldChange(ChannelRefreshField.Handle, "@old", "@a-much-longer-handle"),
            });

        var report = new LibraryImportReport(
            LibraryImportMode.Merge,
            ImportedChannels: 2,
            SkippedDuplicates: 1,
            ReplacedDuplicates: 0,
            ConflictingChannels: 0,
            FailedChannels: 1,
            ImportedCustomCategories: 1,
            MappedCategories: 0,
            AvatarsImported: 1,
            AvatarsSkipped: 0,
            SkippedChannelNames: new[] { "Already there with a long name" },
            FailedChannelNames: new[] { "A broken record with a long name" },
            Warnings: new[]
            {
                new LibraryArchiveWarning(
                    LibraryArchiveWarningCode.MissingAvatar,
                    "avatars/a-missing-file-with-a-long-name.png"),
            },
            BackupPath: System.IO.Path.Combine("backups", "tubenest-backup-with-a-long-name.zip"));

        var dialogs = new Window[]
        {
            new SettingsDialog(CreateSettings(localization)),
            new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path))),
            new ChannelEditorDialog(new ChannelEditorViewModel(
                localization,
                BuiltInCategories.Create(),
                existing: null,
                (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            new CategoryEditorDialog(new CategoryEditorViewModel(
                localization,
                existing: null,
                _ => CategoryValidationResult.Success)),
            new ChannelDeleteDialog(new ChannelDeleteViewModel(
                localization,
                TestData.CreateChannel("Alpha"),
                () => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            new CategoryDeleteDialog(new CategoryDeleteViewModel(
                localization,
                custom,
                channelCount: 3,
                catalog.Categories,
                _ => CategoryValidationResult.Success)),
            new ChannelCategoryDialog(new ChannelCategoryViewModel(
                localization,
                options,
                currentCategoryId: null,
                "Deep Field",
                _ => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            new ChannelRefreshDialog(new ChannelRefreshViewModel(localization, refresh)),
            new ImportPreviewDialog(new ImportPreviewViewModel(localization, harness.Transfer, package)),
            new ImportReportDialog(new ImportReportViewModel(localization, report)),
            new UnexpectedErrorWindow(new UnexpectedErrorViewModel(
                localization,
                new InvalidOperationException("A deliberately long failure message for the stress layout test."),
                temp.Path)),
            new SecondInstanceWindow(),
        };

        try
        {
            foreach (var dialog in dialogs)
            {
                if (dialog.MinWidth > 0)
                {
                    dialog.Width = dialog.MinWidth;
                }

                if (dialog.MinHeight > 0)
                {
                    dialog.Height = dialog.MinHeight;
                }

                AppDirection.Apply(dialog);
                dialog.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(FlowDirection.RightToLeft, dialog.FlowDirection);
                AssertNoHorizontalClipping(dialog);

                dialog.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            foreach (var dialog in dialogs)
            {
                if (dialog.IsVisible)
                {
                    dialog.Close();
                }
            }
        }
    }

    private static LibraryArchivePackage CreatePackage(Channel channel)
    {
        var staging = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "TubeNest.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);

        return new LibraryArchivePackage(
            LibraryArchiveTestSupport.Manifest(1),
            new[] { channel },
            new CategoryDocument(),
            null,
            new Dictionary<string, string>(),
            Array.Empty<LibraryArchiveWarning>(),
            staging);
    }

    private static void AssertNoHorizontalClipping(Window window)
    {
        Dispatcher.UIThread.RunJobs();

        var width = window.ClientSize.Width;
        Assert.True(width > 0, $"{window.GetType().Name} has no client width.");

        // FlowDirection mirrors coordinates, but not sizes. A control wider than the window, or
        // a scroll area whose content is wider than its viewport, is a real horizontal overflow.
        var offenders = window.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && control.Bounds.Width > width + 2)
            .Where(control => control.TemplatedParent is null)
            .Where(control => control is not AvaloniaPath)
            .Where(control => !control.GetVisualAncestors().OfType<Viewbox>().Any())
            .Select(control =>
                $"{control.GetType().Name}({control.Name ?? control.Classes.FirstOrDefault() ?? "?"}) " +
                $"width {control.Bounds.Width:0} > {width:0}")
            .Take(12)
            .ToArray();

        Assert.True(
            offenders.Length == 0,
            $"{window.GetType().Name} has controls wider than its minimum size: " +
            string.Join("; ", offenders));

        foreach (var scroll in window.GetVisualDescendants().OfType<ScrollViewer>())
        {
            if (!scroll.IsEffectivelyVisible || scroll.Bounds.Width <= 0 || scroll.TemplatedParent is not null)
            {
                continue;
            }

            var ancestors = string.Join(
                "/",
                scroll.GetVisualAncestors()
                    .OfType<Control>()
                    .Select(control => control.Name ?? control.GetType().Name)
                    .Take(6));
            Assert.True(
                scroll.Extent.Width <= scroll.Viewport.Width + 2,
                $"{window.GetType().Name} needs horizontal scrolling in " +
                $"{scroll.Name ?? scroll.GetType().Name} ({ancestors}): " +
                $"extent {scroll.Extent.Width:0} > viewport {scroll.Viewport.Width:0}.");
        }
    }
}
