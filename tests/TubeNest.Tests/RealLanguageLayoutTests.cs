using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Helpers;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;
using TubeNest.Views;

namespace TubeNest.Tests;

/// <summary>
/// Layout stress tests with the real pass L2 catalogs. German and Russian are substantially
/// longer than English, so every new language is measured at the default and minimum window
/// size, with real channels and with every dialog. The tests are headless: they prove measure,
/// arrange, clipping and horizontal-scroll behaviour, not a specific DPI rendering.
/// </summary>
public class RealLanguageLayoutTests
{
    private static readonly string[] Languages = { "it", "de", "es", "pt-BR", "ru", "uk", "ja", "zh-CN", "ko" };

    public static TheoryData<string> LanguageCases()
    {
        var data = new TheoryData<string>();
        foreach (var language in Languages)
        {
            data.Add(language);
        }

        return data;
    }

    private sealed class ShellHost : IDisposable
    {
        public ShellHost(string language)
        {
            Localization = TestData.CreateLocalization();
            Localization.SetLanguage(language);
            LocalizationHost.Initialize(Localization);
            AppDirection.Initialize(Localization);
            AppFontFallback.Initialize(Localization);

            // A long, unbroken CJK channel name exercises character wrapping and ellipsis,
            // where a Latin word would have natural spaces to break at.
            var longName = language switch
            {
                "ja" => "とても長いチャンネル名でカードとリストの折り返しを確認するためのテストです",
                "zh-CN" => "这是一个用于验证卡片和列表布局中换行与省略号显示的非常长的频道名称测试",
                "ko" => "카드와목록레이아웃의줄바꿈과말줄임표를확인하기위한매우긴채널이름테스트입니다",
                _ => "A very long channel name that exercises the card and row layout",
            };

            ViewModel = TestData.CreateViewModel(
                TestData.CreateLibrary(
                    TestData.CreateChannel(
                        longName,
                        BuiltInCategories.ArtificialIntelligenceId),
                    TestData.CreateChannel("Beta", BuiltInCategories.ScienceId),
                    TestData.CreateChannel("Gamma", BuiltInCategories.GamingId),
                    TestData.CreateChannel("Delta", BuiltInCategories.MusicId)),
                localization: Localization);
            Settings = CreateSettings(Localization);
            Window = new MainWindow(ViewModel, Settings);
        }

        public MainWindow Window { get; }

        public MainWindowViewModel ViewModel { get; }

        public SettingsViewModel Settings { get; }

        public LocalizationService Localization { get; }

        public void Dispose()
        {
            if (Window.IsVisible)
            {
                Window.Close();
            }

            ViewModel.Dispose();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(LanguageCases))]
    public void The_shell_fits_the_default_and_minimum_window_in_every_new_language(string language)
    {
        using var shell = new ShellHost(language);
        var window = shell.Window;

        try
        {
            window.Width = 1280;
            window.Height = 820;
            window.Show();
            Dispatcher.UIThread.RunJobs();

            AssertLayout(window, language + "/default/grid");
            OpenFlyouts(window, language + "/default");

            shell.ViewModel.SetListViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            AssertLayout(window, language + "/default/list");

            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            Dispatcher.UIThread.RunJobs();

            AssertLayout(window, language + "/minimum/list");

            shell.ViewModel.SetGridViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            AssertLayout(window, language + "/minimum/grid");
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(LanguageCases))]
    public void Every_dialog_fits_at_its_default_and_minimum_size_in_every_new_language(string language)
    {
        var localization = TestData.CreateLocalization();
        localization.SetLanguage(language);
        LocalizationHost.Initialize(localization);
        AppDirection.Initialize(localization);
        AppFontFallback.Initialize(localization);

        using var temp = new TempDirectory();
        using var harness = new LibraryTestHarness();
        using var package = CreatePackage(LibraryArchiveTestSupport.Channel("Alpha"));

        var longCategoryName = language switch
        {
            "ja" => "折り返しと省略表示を確認するための非常に長いカテゴリ名です",
            "zh-CN" => "这是一个用于验证换行和省略号显示的非常长的分类名称",
            "ko" => "줄바꿈과말줄임표표시를확인하기위한매우긴카테고리이름입니다",
            _ => "Photography with a deliberately long category name",
        };
        var custom = new Category
        {
            Id = "custom-photography",
            BaseName = longCategoryName,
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

        var dialogs = new Func<Window>[]
        {
            () => new SettingsDialog(CreateSettings(localization)),
            () => new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path))),
            () => new ChannelEditorDialog(new ChannelEditorViewModel(
                localization,
                BuiltInCategories.Create(),
                existing: null,
                (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            () => new CategoryEditorDialog(new CategoryEditorViewModel(
                localization,
                existing: null,
                _ => CategoryValidationResult.Success)),
            () => new ChannelDeleteDialog(new ChannelDeleteViewModel(
                localization,
                TestData.CreateChannel("Alpha"),
                () => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            () => new CategoryDeleteDialog(new CategoryDeleteViewModel(
                localization,
                custom,
                channelCount: 3,
                catalog.Categories,
                _ => CategoryValidationResult.Success)),
            () => new ChannelCategoryDialog(new ChannelCategoryViewModel(
                localization,
                options,
                currentCategoryId: null,
                "Deep Field",
                _ => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))))),
            () => new ChannelRefreshDialog(new ChannelRefreshViewModel(localization, refresh)),
            () => new ImportPreviewDialog(new ImportPreviewViewModel(localization, harness.Transfer, package)),
            () => new ImportReportDialog(new ImportReportViewModel(localization, report)),
            () => new UnexpectedErrorWindow(new UnexpectedErrorViewModel(
                localization,
                new InvalidOperationException("A deliberately long failure message for the stress layout test."),
                temp.Path)),
            () => new SecondInstanceWindow(),
        };

        try
        {
            foreach (var factory in dialogs)
            {
                using var first = new DialogLifetime(factory());
                AssertLayout(first.Window, language + "/" + first.Window.GetType().Name + "/default");

                using var second = new DialogLifetime(factory());
                if (second.Window.MinWidth > 0)
                {
                    second.Window.Width = second.Window.MinWidth;
                }

                if (second.Window.MinHeight > 0)
                {
                    second.Window.Height = second.Window.MinHeight;
                }

                AssertLayout(second.Window, language + "/" + second.Window.GetType().Name + "/minimum");
            }
        }
        finally
        {
            Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class DialogLifetime : IDisposable
    {
        public DialogLifetime(Window window)
        {
            Window = window;
            AppDirection.Apply(window);
            window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public Window Window { get; }

        public void Dispose()
        {
            if (Window.IsVisible)
            {
                Window.Close();
            }

            Dispatcher.UIThread.RunJobs();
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

    private static void OpenFlyouts(Window window, string context)
    {
        foreach (var name in new[] { "SortButton", "CategorySortButton" })
        {
            var button = window.FindControl<Button>(name);
            Assert.NotNull(button);
            Assert.NotNull(button!.Flyout);
            button.Flyout!.ShowAt(button);
            Dispatcher.UIThread.RunJobs();

            Assert.True(
                window.GetVisualDescendants().OfType<MenuItem>().Any(),
                $"{context}: {name} menu did not open.");
            AssertNoHorizontalClipping(window, context + "/" + name);

            button.Flyout.Hide();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void AssertLayout(Window window, string context)
    {
        Dispatcher.UIThread.RunJobs();

        AssertNoHorizontalClipping(window, context);
        AssertInteractiveControlsStayInside(window, context);
        AssertNoStackPanelOverlap(window, context);
        AssertNoTextOverflow(window, context);
        AssertNoVerticalTextClipping(window, context);
        AssertCjkTextFitsOrEllipsizes(window, context);
    }

    private static void AssertNoHorizontalClipping(Window window, string context)
    {
        var width = window.ClientSize.Width;
        Assert.True(width > 0, $"{context}: no client width.");

        var offenders = window.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control.IsEffectivelyVisible && control.Bounds.Width > width + 2)
            .Where(control => control.TemplatedParent is null)
            .Where(control => control is not Avalonia.Controls.Shapes.Path)
            .Where(control => !control.GetVisualAncestors().OfType<Viewbox>().Any())
            .Select(control =>
                $"{control.GetType().Name}({control.Name ?? control.Classes.FirstOrDefault() ?? "?"}) " +
                $"width {control.Bounds.Width:0} > {width:0}")
            .Take(12)
            .ToArray();

        Assert.True(
            offenders.Length == 0,
            $"{context}: controls wider than the window: {string.Join("; ", offenders)}");

        foreach (var scroll in window.GetVisualDescendants().OfType<ScrollViewer>())
        {
            if (!scroll.IsEffectivelyVisible || scroll.Bounds.Width <= 0 || scroll.TemplatedParent is not null)
            {
                continue;
            }

            Assert.True(
                scroll.Extent.Width <= scroll.Viewport.Width + 2,
                $"{context}: horizontal scrolling in {scroll.Name ?? scroll.GetType().Name}: " +
                $"extent {scroll.Extent.Width:0} > viewport {scroll.Viewport.Width:0}.");
        }
    }

    private static void AssertInteractiveControlsStayInside(Window window, string context)
    {
        var width = window.ClientSize.Width;
        var height = window.ClientSize.Height;

        foreach (var control in window.GetVisualDescendants()
                     .OfType<Control>()
                     .Where(IsInteractive)
                     .Where(control => control.IsEffectivelyVisible))
        {
            if (control.GetVisualAncestors().OfType<ScrollViewer>().Any())
            {
                continue;
            }

            var origin = control.TranslatePoint(new Point(0, 0), window);
            if (origin is null)
            {
                continue;
            }

            Assert.True(
                origin.Value.X >= -2 &&
                origin.Value.Y >= -2 &&
                origin.Value.X + control.Bounds.Width <= width + 2 &&
                origin.Value.Y + control.Bounds.Height <= height + 2,
                $"{context}: {control.GetType().Name}({control.Name ?? "?"}) is outside the window " +
                $"({origin.Value.X:0},{origin.Value.Y:0} {control.Bounds.Width:0}x{control.Bounds.Height:0}).");
        }
    }

    private static void AssertNoStackPanelOverlap(Window window, string context)
    {
        foreach (var panel in window.GetVisualDescendants().OfType<Panel>())
        {
            if (panel is not StackPanel and not WrapPanel)
            {
                continue;
            }

            var children = panel.Children
                .OfType<Control>()
                .Where(IsInteractive)
                .Where(control => control.IsEffectivelyVisible)
                .ToArray();

            for (var left = 0; left < children.Length; left++)
            {
                for (var right = left + 1; right < children.Length; right++)
                {
                    var a = children[left].TranslatePoint(new Point(0, 0), panel);
                    var b = children[right].TranslatePoint(new Point(0, 0), panel);
                    if (a is null || b is null)
                    {
                        continue;
                    }

                    var overlap = new Rect(a.Value, children[left].Bounds.Size)
                        .Intersect(new Rect(b.Value, children[right].Bounds.Size));

                    Assert.True(
                        overlap.Width <= 2 || overlap.Height <= 2,
                        $"{context}: interactive controls overlap in {panel.GetType().Name}: " +
                        $"{children[left].Name ?? children[left].GetType().Name} and " +
                        $"{children[right].Name ?? children[right].GetType().Name} " +
                        $"overlap {overlap.Width:0}x{overlap.Height:0}.");
                }
            }
        }
    }

    private static void AssertNoVerticalTextClipping(Window window, string context)
    {
        foreach (var text in window.GetVisualDescendants()
                     .OfType<TextBlock>()
                     .Where(block => block.IsEffectivelyVisible && !string.IsNullOrEmpty(block.Text)))
        {
            var fontSize = text.FontSize > 0 ? text.FontSize : 12;

            // A collapsed or clipped line is shorter than its own font size. CJK glyphs are
            // taller than Latin ones, so the tolerance stays deliberately small and the
            // fallback chain is installed by AppFontFallback before this assertion runs.
            Assert.True(
                text.Bounds.Height + 0.5 >= fontSize * 0.9,
                $"{context}: text '{Shorten(text.Text)}' collapsed to {text.Bounds.Height:0.#} px " +
                $"for a {fontSize:0.#} px font.");

            if (text.GetVisualParent() is not Control parent || parent.Bounds.Height <= 0)
            {
                continue;
            }

            var origin = text.TranslatePoint(new Point(0, 0), parent);
            if (origin is null)
            {
                continue;
            }

            Assert.True(
                origin.Value.Y >= -2 &&
                origin.Value.Y + text.Bounds.Height <= parent.Bounds.Height + 2,
                $"{context}: text '{Shorten(text.Text)}' is vertically clipped by " +
                $"{parent.GetType().Name}: {origin.Value.Y:0.#}+{text.Bounds.Height:0.#} " +
                $"outside {parent.Bounds.Height:0.#}.");
        }
    }

    private static void AssertCjkTextFitsOrEllipsizes(Window window, string context)
    {
        foreach (var text in window.GetVisualDescendants()
                     .OfType<TextBlock>()
                     .Where(block => block.IsEffectivelyVisible && !string.IsNullOrEmpty(block.Text)))
        {
            if (!text.Text!.Any(IsCjk))
            {
                continue;
            }

            if (text.GetVisualParent() is not Control parent || parent.Bounds.Width <= 0)
            {
                continue;
            }

            // CJK text has no spaces, so a regression in wrapping or ellipsis shows up as a
            // TextBlock wider than its slot rather than as a too-long last word.
            Assert.True(
                text.Bounds.Width <= parent.Bounds.Width + 2,
                $"{context}: CJK text '{Shorten(text.Text)}' is {text.Bounds.Width:0} px wide " +
                $"inside a {parent.GetType().Name} of {parent.Bounds.Width:0} px.");
        }
    }

    private static bool IsCjk(char character) =>
        character is >= '\u3040' and <= '\u30FF' or
            >= '\u3400' and <= '\u4DBF' or
            >= '\u4E00' and <= '\u9FFF' or
            >= '\uAC00' and <= '\uD7AF' or
            >= '\u1100' and <= '\u11FF';

    private static void AssertNoTextOverflow(Window window, string context)
    {
        foreach (var text in window.GetVisualDescendants()
                     .OfType<TextBlock>()
                     .Where(block => block.IsEffectivelyVisible && !string.IsNullOrEmpty(block.Text)))
        {
            if (text.TextWrapping != TextWrapping.NoWrap || text.TextTrimming != TextTrimming.None)
            {
                continue;
            }

            if (text.GetVisualAncestors().OfType<ScrollViewer>().Any() ||
                text.GetVisualAncestors().OfType<Viewbox>().Any())
            {
                continue;
            }

            if (text.GetVisualParent() is not Control parent)
            {
                continue;
            }

            Assert.True(
                text.Bounds.Width <= parent.Bounds.Width + 2,
                $"{context}: unwrapped text '{Shorten(text.Text)}' is {text.Bounds.Width:0} px wide " +
                $"inside a {parent.GetType().Name} of {parent.Bounds.Width:0} px.");
        }
    }

    private static string Shorten(string? value) =>
        value is null ? string.Empty : value.Length <= 32 ? value : value[..29] + "…";

    private static bool IsInteractive(Control control) =>
        control is Button or TextBox or ComboBox or CheckBox or RadioButton or ToggleButton;
}
