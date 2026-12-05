using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TubeNest.Controls;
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
/// Realized icon audit. Property and catalog tests cannot see a missing control template, a
/// zero-sized slot or a glyph painted in the background colour, so this suite walks the actual
/// visual tree of the shell and every dialog and checks what Avalonia would draw.
/// </summary>
public class IconRenderingTests
{
    private const double MinimumIconContrast = 3.0;

    private static readonly ThemeVariant[] Themes = { ThemeVariant.Light, ThemeVariant.Dark };

    private static readonly string[] Languages = { "en", "ar" };

    /// <summary>A shell with real rows, avatars, favorites and both icon-bearing views.</summary>
    private sealed class ShellHost : IDisposable
    {
        private static readonly Bitmap Avatar = LoadAvatar();

        private readonly TempDirectory _temp = new();
        private readonly ChannelLibraryPersistence _persistence;

        public ShellHost(string language, ThemeVariant variant)
        {
            Localization = TestData.CreateLocalization();
            Localization.SetLanguage(language);
            LocalizationHost.Initialize(Localization);

            var application = Application.Current!;
            application.RequestedThemeVariant = variant;

            var library = TestData.CreateLibrary(
                WithThumbnail(TestData.CreateChannel(
                    "Alpha",
                    BuiltInCategories.GamingId,
                    favorite: true,
                    sortOrder: 0)),
                WithThumbnail(TestData.CreateChannel(
                    "Beta",
                    BuiltInCategories.ScienceId,
                    sortOrder: 1)),
                WithThumbnail(TestData.CreateChannel(
                    "Gamma",
                    BuiltInCategories.GamingId,
                    sortOrder: 2)));

            _persistence = new ChannelLibraryPersistence(library, new FakeChannelStore());
            _persistence.Activate();
            var manager = new ChannelManager(
                library,
                TestData.CreateCatalog(),
                _persistence,
                new AvatarCache(_temp.Path));

            ViewModel = TestData.CreateViewModel(
                library,
                localization: Localization,
                channelManager: manager,
                avatars: new StaticAvatarProvider(Avatar));

            Settings = CreateSettings(Localization);
            Window = new MainWindow(ViewModel, Settings) { Width = 1280, Height = 820 };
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
            _persistence.Dispose();
            _temp.Dispose();
            Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }

        private static Channel WithThumbnail(Channel channel)
        {
            channel.ThumbnailPath = "avatars/test.png";
            return channel;
        }

        private static Bitmap LoadAvatar()
        {
            using var stream = AssetLoader.Open(new Uri("avares://TubeNest/Assets/logo.png"));
            return new Bitmap(stream);
        }
    }

    private sealed class StaticAvatarProvider(Bitmap image) : IAvatarImageProvider
    {
        public Bitmap? Get(string? relativePath) => image;
    }

    private static SettingsViewModel CreateSettings(ILocalizationService localization) =>
        new(
            localization,
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            new RecordingSettingsService(),
            new InMemorySecretsStore(),
            new FakeYouTubeService());

    [AvaloniaFact]
    public void Every_visible_icon_in_the_shell_renders_in_both_directions_and_themes()
    {
        foreach (var variant in Themes)
        {
            foreach (var language in Languages)
            {
                using var host = new ShellHost(language, variant);
                var context = $"{language}/{variant}";

                AssertVisibleIcons(host.Window, context + "/grid", minimum: 25);
                AssertIconKeysVisible(
                    host.Window,
                    context + "/grid",
                    UiIcons.OpenPlay,
                    UiIcons.More,
                    UiIcons.Favorite,
                    UiIcons.Filter,
                    UiIcons.Plus,
                    UiIcons.Settings,
                    UiIcons.Info,
                    "gamepad",
                    "flask");
                AssertCardDragGrip(host.Window, context + "/grid");

                OpenAndAuditFlyouts(host, context);

                var first = host.ViewModel.VisibleChannels[0];
                first.IsSelected = true;
                Dispatcher.UIThread.RunJobs();
                AssertIconKeysVisible(host.Window, context + "/selected", UiIcons.Check);
                AssertVisibleIcons(host.Window, context + "/selected", minimum: 25);
                first.IsSelected = false;

                var addChannel = host.Window.FindControl<Button>("AddChannelButton");
                Assert.NotNull(addChannel);
                addChannel!.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();
                AssertVisibleIcons(host.Window, context + "/disabled", minimum: 25);
                addChannel.IsEnabled = true;

                var open = host.Window.GetVisualDescendants()
                    .OfType<Button>()
                    .First(button => button.Classes.Contains("channelOpen"));
                var openCentre = open.TranslatePoint(
                    new Point(open.Bounds.Width / 2, open.Bounds.Height / 2),
                    host.Window);
                Assert.NotNull(openCentre);
                try
                {
                    host.Window.MouseMove(openCentre!.Value);
                    Dispatcher.UIThread.RunJobs();
                    AssertVisibleIcons(host.Window, context + "/hover", minimum: 25);

                    host.Window.MouseDown(openCentre.Value, MouseButton.Left);
                    Dispatcher.UIThread.RunJobs();
                    AssertVisibleIcons(host.Window, context + "/pressed", minimum: 25);
                }
                finally
                {
                    host.Window.MouseUp(new Point(1, 1), MouseButton.Left);
                    host.Window.MouseMove(new Point(1, 1));
                    Dispatcher.UIThread.RunJobs();
                }

                host.ViewModel.SetListViewCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                AssertIconKeysVisible(host.Window, context + "/list", UiIcons.Grip, UiIcons.OpenPlay, UiIcons.More);
                AssertVisibleIcons(host.Window, context + "/list", minimum: 25);
            }
        }
    }

    private static void AssertCardDragGrip(Visual root, string context)
    {
        var grip = root.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("dragGrip") && border.IsEffectivelyVisible);
        Assert.NotNull(grip);
        Assert.True(
            grip!.Bounds.Width >= 30 && grip.Bounds.Height >= 2,
            $"{context}: the card drag grip collapsed to {grip.Bounds}.");

        var card = grip.GetVisualAncestors()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("channelCard"));
        Assert.NotNull(card);
        AssertPaint(grip.Background, null, ResolveBackground(card!), context + "/drag-grip", "dragGrip");
    }

    private static void OpenAndAuditFlyouts(ShellHost host, string context)
    {
        var sort = host.Window.FindControl<Button>("SortButton");
        Assert.NotNull(sort);
        Assert.NotNull(sort!.Flyout);
        sort.Flyout!.ShowAt(sort);
        Dispatcher.UIThread.RunJobs();
        Assert.True(host.Window.GetVisualDescendants().OfType<MenuItem>().Any(), $"{context}: sort menu did not open.");
        AssertVisibleIcons(host.Window, context + "/sort-menu", minimum: 25);
        sort.Flyout.Hide();
        Dispatcher.UIThread.RunJobs();

        var categorySort = host.Window.FindControl<Button>("CategorySortButton");
        Assert.NotNull(categorySort);
        Assert.NotNull(categorySort!.Flyout);
        categorySort.Flyout!.ShowAt(categorySort);
        Dispatcher.UIThread.RunJobs();
        Assert.True(host.Window.GetVisualDescendants().OfType<MenuItem>().Any(), $"{context}: category sort menu did not open.");
        AssertVisibleIcons(host.Window, context + "/category-sort-menu", minimum: 25);
        categorySort.Flyout.Hide();
        Dispatcher.UIThread.RunJobs();

        var channelMenu = host.Window.GetVisualDescendants()
            .OfType<Button>()
            .First(button => button.Classes.Contains("channelMenu"));
        Assert.NotNull(channelMenu.Flyout);
        channelMenu.Flyout!.ShowAt(channelMenu);
        Dispatcher.UIThread.RunJobs();
        Assert.True(
            host.Window.GetVisualDescendants().OfType<MenuItem>().Any(),
            $"{context}: channel actions menu did not open.");
        AssertVisibleIcons(host.Window, context + "/channel-menu", minimum: 25);
        channelMenu.Flyout.Hide();
        Dispatcher.UIThread.RunJobs();

        var card = host.Window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("channelCard"));
        Assert.NotNull(card.ContextFlyout);
        card.ContextFlyout!.ShowAt(card);
        Dispatcher.UIThread.RunJobs();
        Assert.True(
            host.Window.GetVisualDescendants().OfType<MenuItem>().Any(),
            $"{context}: card context menu did not open.");
        AssertVisibleIcons(host.Window, context + "/card-context-menu", minimum: 25);
        card.ContextFlyout.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Every_title_bar_glyph_renders()
    {
        var application = Application.Current!;

        try
        {
            var theme = (ControlTheme)application.FindResource("TubeNestWindowDecorations")!;
            var template = (IWindowDrawnDecorationsTemplate)theme.Setters
                .OfType<Setter>()
                .First(setter => setter.Property == WindowDrawnDecorations.TemplateProperty)
                .Value!;

            foreach (var variant in Themes)
            {
                application.RequestedThemeVariant = variant;
                var content = template.Build().Result;
                var overlay = (Control)content.Overlay!;
                var window = new Window
                {
                    Width = 640,
                    Height = 120,
                    Content = overlay,
                };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    AssertVisibleIcons(window, $"titlebar/{variant}", minimum: 4);
                    AssertIconKeysVisible(
                        window,
                        $"titlebar/{variant}",
                        UiIcons.Minimize,
                        UiIcons.Maximize,
                        UiIcons.WindowClose);
                }
                finally
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }
            }
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Every_visible_icon_in_dialogs_and_pickers_renders()
    {
        var application = Application.Current!;

        try
        {
            foreach (var variant in Themes)
            {
                application.RequestedThemeVariant = variant;

                foreach (var language in Languages)
                {
                    var localization = TestData.CreateLocalization();
                    localization.SetLanguage(language);
                    LocalizationHost.Initialize(localization);

                    using var temp = new TempDirectory();
                    using var harness = new LibraryTestHarness();
                    using var package = CreateImportPackage(LibraryArchiveTestSupport.Channel("Alpha"));
                    var context = $"{language}/{variant}/dialogs";

                    var about = new AboutWindow(new AboutViewModel(new PersistencePaths(temp.Path)));
                    ShowAndAudit(about, context + "/About", minimum: 1);
                    about.Close();

                    var categoryViewModel = new CategoryEditorViewModel(
                        localization,
                        existing: null,
                        _ => CategoryValidationResult.Success);
                    var categoryDialog = new CategoryEditorDialog(categoryViewModel);
                    ShowAndAudit(categoryDialog, context + "/Category editor", minimum: 1);

                    var iconPicker = categoryDialog.GetVisualDescendants()
                        .OfType<ComboBox>()
                        .First(combo => combo.ItemsSource is IEnumerable<CategoryIconOption>);
                    iconPicker.IsDropDownOpen = true;
                    Dispatcher.UIThread.RunJobs();
                    AssertVisibleIcons(categoryDialog, context + "/Category editor/icon picker", minimum: 3);
                    iconPicker.IsDropDownOpen = false;
                    Dispatcher.UIThread.RunJobs();
                    categoryDialog.Close();

                    var channelViewModel = new ChannelEditorViewModel(
                        localization,
                        BuiltInCategories.Create(),
                        existing: null,
                        (_, _) => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));
                    var channelDialog = new ChannelEditorDialog(channelViewModel);
                    ShowAndAudit(channelDialog, context + "/Channel editor", minimum: 1);

                    var channelPicker = channelDialog.GetVisualDescendants().OfType<CategoryPicker>().First();
                    channelPicker.Open();
                    Dispatcher.UIThread.RunJobs();
                    AssertVisibleIcons(channelDialog, context + "/Channel editor/category picker", minimum: 2);
                    channelPicker.Close();
                    Dispatcher.UIThread.RunJobs();
                    channelDialog.Close();

                    var catalog = TestData.CreateCatalog();
                    var custom = new Category
                    {
                        Id = "custom-photography",
                        BaseName = "Photography",
                        Icon = "tag",
                        Color = "#112233",
                    };
                    catalog.Add(custom);

                    var deleteChannel = new ChannelDeleteDialog(new ChannelDeleteViewModel(
                        localization,
                        TestData.CreateChannel("Alpha"),
                        () => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha")))));
                    ShowAndAudit(deleteChannel, context + "/Channel delete", minimum: 0);
                    deleteChannel.Close();

                    var deleteCategory = new CategoryDeleteDialog(new CategoryDeleteViewModel(
                        localization,
                        custom,
                        channelCount: 2,
                        catalog.Categories,
                        _ => CategoryValidationResult.Success));
                    ShowAndAudit(deleteCategory, context + "/Category delete", minimum: 0);
                    deleteCategory.Close();

                    var categoryPickerViewModel = new ChannelCategoryViewModel(
                        localization,
                        new[]
                        {
                            new ChannelCategoryOption(BuiltInCategories.GamingId, "Gaming", "gamepad"),
                            new ChannelCategoryOption(null, "Uncategorized", CategoryIcons.UncategorizedKey),
                        },
                        currentCategoryId: BuiltInCategories.GamingId,
                        channelName: "Alpha",
                        _ => Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Alpha"))));
                    var channelCategoryDialog = new ChannelCategoryDialog(categoryPickerViewModel);
                    ShowAndAudit(channelCategoryDialog, context + "/Channel category", minimum: 1);
                    var categoryPicker = channelCategoryDialog.GetVisualDescendants().OfType<CategoryPicker>().First();
                    categoryPicker.Open();
                    Dispatcher.UIThread.RunJobs();
                    AssertVisibleIcons(channelCategoryDialog, context + "/Channel category/picker", minimum: 3);
                    categoryPicker.Close();
                    Dispatcher.UIThread.RunJobs();
                    channelCategoryDialog.Close();

                    var preview = new ChannelRefreshPreview(
                        Guid.NewGuid(),
                        "Alpha",
                        new ChannelMetadata { Name = "Alpha" },
                        new[] { new ChannelRefreshFieldChange(ChannelRefreshField.Name, "Alpha", "Alpha 2") });
                    var refreshDialog = new ChannelRefreshDialog(new ChannelRefreshViewModel(localization, preview));
                    ShowAndAudit(refreshDialog, context + "/Channel refresh", minimum: 1);
                    refreshDialog.Close();

                    var importPreview = new ImportPreviewDialog(
                        new ImportPreviewViewModel(localization, harness.Transfer, package));
                    ShowAndAudit(importPreview, context + "/Import preview", minimum: 0);
                    importPreview.Close();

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
                        SkippedChannelNames: new[] { "Already there" },
                        FailedChannelNames: new[] { "Broken record" },
                        Warnings: new[]
                        {
                            new LibraryArchiveWarning(
                                LibraryArchiveWarningCode.MissingAvatar,
                                "avatars/missing.png"),
                        },
                        BackupPath: System.IO.Path.Combine("backups", "tubenest-backup.zip"));
                    var reportDialog = new ImportReportDialog(new ImportReportViewModel(localization, report));
                    ShowAndAudit(reportDialog, context + "/Import report", minimum: 0);
                    reportDialog.Close();

                    var errorDialog = new UnexpectedErrorWindow(new UnexpectedErrorViewModel(
                        localization,
                        new InvalidOperationException("A deliberately failed operation."),
                        temp.Path));
                    ShowAndAudit(errorDialog, context + "/Unexpected error", minimum: 0);
                    errorDialog.Close();

                    var secondInstance = new SecondInstanceWindow();
                    ShowAndAudit(secondInstance, context + "/Second instance", minimum: 0);
                    secondInstance.Close();

                    var settings = new SettingsDialog(CreateSettings(localization));
                    ShowAndAudit(settings, context + "/Settings", minimum: 1);
                    AssertIconKeysVisible(settings, context + "/Settings", UiIcons.Globe);
                    settings.Close();
                }
            }
        }
        finally
        {
            application.RequestedThemeVariant = ThemeVariant.Default;
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static LibraryArchivePackage CreateImportPackage(Channel channel)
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

    private static void ShowAndAudit(Window window, string context, int minimum)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
        AssertVisibleIcons(window, context, minimum);
    }

    private static void AssertVisibleIcons(Visual root, string context, int minimum)
    {
        var checkedCount = 0;

        foreach (var icon in root.GetVisualDescendants()
                     .OfType<Control>()
                     .Where(control => control is AppIcon or AppPath or AppImage))
        {
            if (!icon.IsEffectivelyVisible)
            {
                continue;
            }

            checkedCount++;
            AssertIconSlot(icon, context);

            switch (icon)
            {
                case AppIcon appIcon:
                    AssertAppIcon(appIcon, context);
                    break;
                case AppPath appPath:
                    AssertPainting(appPath, context);
                    break;
                case AppImage image:
                    Assert.NotNull(image.Source);
                    Assert.True(
                        image.Source!.Size.Width > 0 && image.Source.Size.Height > 0,
                        $"{context}: {Describe(image)} has an empty image source.");
                    break;
            }
        }

        Assert.True(
            checkedCount >= minimum,
            $"{context}: found {checkedCount} visible catalog icons, expected at least {minimum}.");
    }

    private static void AssertIconSlot(Control icon, string context)
    {
        Assert.True(icon.Opacity > 0, $"{context}: {Describe(icon)} is fully transparent.");
        Assert.True(
            icon.Bounds.Width > 0 && icon.Bounds.Height > 0,
            $"{context}: {Describe(icon)} collapsed to {icon.Bounds}.");

        var minimumWidth = double.IsNaN(icon.Width) ? (icon is AppImage ? 1.0 : 4.0) : 0.5;
        var minimumHeight = double.IsNaN(icon.Height) ? (icon is AppImage ? 1.0 : 4.0) : 0.5;
        Assert.True(
            icon.Bounds.Width >= minimumWidth && icon.Bounds.Height >= minimumHeight,
            $"{context}: {Describe(icon)} is only {icon.Bounds.Width:0.#}x{icon.Bounds.Height:0.#}.");

        if (!double.IsNaN(icon.Width))
        {
            Assert.InRange(icon.Bounds.Width, icon.Width - 1.0, icon.Width + 1.0);
        }

        if (!double.IsNaN(icon.Height))
        {
            Assert.InRange(icon.Bounds.Height, icon.Height - 1.0, icon.Height + 1.0);
        }
    }

    private static void AssertAppIcon(AppIcon icon, string context)
    {
        Assert.NotNull(icon.Data);
        Assert.True(
            icon.Data!.Bounds.Width > 0 && icon.Data.Bounds.Height > 0,
            $"{context}: {Describe(icon)} has an empty geometry.");
        Assert.NotNull(icon.Foreground);
        Assert.NotNull(icon.Template);

        var painted = icon.GetVisualDescendants().OfType<AvaloniaPath>().FirstOrDefault();
        Assert.True(
            painted is not null,
            $"{context}: {Describe(icon)} has no painted Path; the PathIcon theme did not apply.");
        Assert.True(
            painted!.Bounds.Width > 0 && painted.Bounds.Height > 0,
            $"{context}: {Describe(icon)} painted path collapsed to {painted.Bounds}.");
        Assert.True(painted.Opacity > 0, $"{context}: {Describe(icon)} painted path is transparent.");
        Assert.NotNull(painted.Data);

        var background = ResolveBackground(icon);
        AssertPaint(painted.Fill, painted.Stroke, background, context, Describe(icon));
    }

    private static void AssertPainting(AppPath icon, string context)
    {
        Assert.NotNull(icon.Data);
        Assert.True(
            icon.Data!.Bounds.Width > 0 && icon.Data.Bounds.Height > 0,
            $"{context}: {Describe(icon)} has an empty geometry.");

        var background = ResolveBackground(icon);
        AssertPaint(icon.Fill, icon.Stroke, background, context, Describe(icon));
    }

    private static void AssertPaint(IBrush? fill, IBrush? stroke, Color background, string context, string label)
    {
        var color = FirstVisibleColor(fill) ?? FirstVisibleColor(stroke);
        Assert.True(color is not null, $"{context}: {label} has no visible fill or stroke.");

        var composited = CompositeOver(color!.Value, background);
        var ratio = AccentPalette.ContrastRatio(composited, background);
        Assert.True(
            ratio >= MinimumIconContrast,
            $"{context}: {label} is {Hex(composited)} on {Hex(background)}, only {ratio:0.00}:1.");
    }

    private static Color? FirstVisibleColor(IBrush? brush) => brush switch
    {
        ISolidColorBrush solid => EnumerateBrushes(solid)
            .Cast<Color?>()
            .FirstOrDefault(color => color is { A: > 0 }),
        IGradientBrush gradient => EnumerateBrushes(gradient)
            .Cast<Color?>()
            .FirstOrDefault(color => color is { A: > 0 }),
        _ => null,
    };

    private static Color ResolveBackground(Visual icon)
    {
        var layers = new List<Color>();
        foreach (var ancestor in icon.GetSelfAndVisualAncestors())
        {
            if (ancestor is Control control && TryBackground(control, out var color) && color.A > 0)
            {
                layers.Add(color);
            }
        }

        if (layers.Count == 0)
        {
            return ThemeColor("WindowBackgroundColor") ?? Colors.White;
        }

        var result = layers[^1];
        if (result.A < 255)
        {
            result = CompositeOver(result, ThemeColor("WindowBackgroundColor") ?? Colors.White);
        }

        for (var index = layers.Count - 2; index >= 0; index--)
        {
            result = CompositeOver(layers[index], result);
        }

        return result;
    }

    private static bool TryBackground(Control control, out Color color)
    {
        IBrush? brush = control switch
        {
            Border border => border.Background,
            ContentPresenter presenter => presenter.Background,
            TemplatedControl templated => templated.Background,
            Panel panel => panel.Background,
            _ => null,
        };

        foreach (var candidate in EnumerateBrushes(brush))
        {
            if (candidate.A > 0)
            {
                color = candidate;
                return true;
            }
        }

        color = default;
        return false;
    }

    private static IEnumerable<Color> EnumerateBrushes(IBrush? brush)
    {
        if (brush is null || brush.Opacity <= 0)
        {
            yield break;
        }

        switch (brush)
        {
            case ISolidColorBrush solid:
                yield return WithOpacity(solid.Color, brush.Opacity);
                break;
            case IGradientBrush gradient:
                foreach (var stop in gradient.GradientStops)
                {
                    yield return WithOpacity(stop.Color, brush.Opacity);
                }

                break;
        }
    }

    private static Color WithOpacity(Color color, double opacity)
    {
        var alpha = Math.Clamp((int)Math.Round(color.A * opacity), 0, 255);
        return Color.FromArgb((byte)alpha, color.R, color.G, color.B);
    }

    private static Color? ThemeColor(string key)
    {
        var application = Application.Current!;
        if (application.TryGetResource(key, application.ActualThemeVariant, out var value))
        {
            return value switch
            {
                Color color => color,
                ISolidColorBrush brush => brush.Color,
                _ => null,
            };
        }

        return null;
    }

    private static Color CompositeOver(Color top, Color bottom)
    {
        if (top.A == 255)
        {
            return top;
        }

        var alpha = top.A / 255.0;
        return Color.FromArgb(
            255,
            (byte)Math.Round((top.R * alpha) + (bottom.R * (1 - alpha))),
            (byte)Math.Round((top.G * alpha) + (bottom.G * (1 - alpha))),
            (byte)Math.Round((top.B * alpha) + (bottom.B * (1 - alpha))));
    }

    private static void AssertIconKeysVisible(Visual root, string context, params string[] keys)
    {
        var visible = root.GetVisualDescendants()
            .OfType<Control>()
            .Where(icon => icon.IsEffectivelyVisible)
            .Select(icon => icon switch
            {
                AppIcon appIcon => appIcon.IconKey,
                AppPath appPath => appPath.IconKey,
                _ => null,
            })
            .Where(key => key is not null)
            .ToHashSet(StringComparer.Ordinal)!;

        foreach (var key in keys)
        {
            Assert.True(visible.Contains(key), $"{context}: expected a visible '{key}' icon.");
        }
    }

    private static string Describe(Control icon) => icon switch
    {
        AppIcon appIcon => $"AppIcon('{appIcon.IconKey}')",
        AppPath appPath => $"AppPath('{appPath.IconKey}')",
        _ => icon.GetType().Name,
    };

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
