using TubeNest.Infrastructure;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Library;
using TubeNest.Services.Themes;

namespace TubeNest.Tests;

/// <summary>
/// Builds a complete library-archive stack over a throw-away data folder. Everything the import
/// flow touches (library, catalog, settings, avatar cache, stores, backups) is wired exactly as
/// the application does it, so the tests exercise the real collaboration instead of mocks.
/// </summary>
internal sealed class LibraryTestHarness : IDisposable
{
    private readonly TempDirectory _temp;

    public LibraryTestHarness(
        IEnumerable<Channel>? channels = null,
        IEnumerable<Category>? categories = null,
        AppSettings? settings = null,
        IChannelStore? channelStore = null,
        ICategoryStore? categoryStore = null,
        ISettingsStore? settingsStore = null,
        IUiDispatcher? dispatcher = null,
        IThemeService? theme = null,
        IAccentService? accent = null)
    {
        _temp = new TempDirectory();
        DataDirectory = _temp.Path;
        Paths = new PersistencePaths(DataDirectory);

        Library = TestData.CreateLibrary((channels ?? Array.Empty<Channel>()).ToArray());
        Catalog = new CategoryCatalog((categories ?? BuiltInCategories.Create()).ToList());
        var initialSettings = settings ?? new AppSettings();
        Settings = new SettingsService(new FakeSettingsStore(), initialSettings);
        Theme = theme ?? new ThemeService(new RecordingThemeApplier());
        Accent = accent ?? new AccentService(new RecordingAccentApplier());
        Theme.Apply(initialSettings.Theme);
        Accent.Apply(initialSettings.AccentColor);
        Avatars = new AvatarCache(DataDirectory);

        ChannelStore = channelStore ?? new ChannelStore(Paths.ChannelsFile);
        CategoryStore = categoryStore ?? new CategoryStore(Paths.CategoriesFile);
        SettingsStore = settingsStore ?? new SettingsStore(Paths.SettingsFile);

        Exporter = new LibraryArchiveExporter(Library, Catalog, Avatars, Settings);
        Reader = new LibraryArchiveReader();
        Planner = new LibraryImportPlanner(Library, Catalog, Settings);
        Backups = new LibraryBackupService(Paths, Exporter);
        Persistence = new ChannelLibraryPersistence(Library, ChannelStore);
        Applier = new LibraryImportApplier(
            Library,
            Catalog,
            ChannelStore,
            CategoryStore,
            Settings,
            SettingsStore,
            Theme,
            Accent,
            Avatars,
            Backups,
            Persistence,
            dispatcher ?? new InlineUiDispatcher(),
            Paths);
        Transfer = new LibraryTransferService(Exporter, Reader, Planner, Applier, Backups);
    }

    public string DataDirectory { get; }

    public PersistencePaths Paths { get; }

    public ChannelLibrary Library { get; }

    public CategoryCatalog Catalog { get; }

    public SettingsService Settings { get; }

    public IThemeService Theme { get; }

    public IAccentService Accent { get; }

    public AvatarCache Avatars { get; }

    public IChannelStore ChannelStore { get; }

    public ICategoryStore CategoryStore { get; }

    public ISettingsStore SettingsStore { get; }

    public LibraryArchiveExporter Exporter { get; }

    public LibraryArchiveReader Reader { get; }

    public LibraryImportPlanner Planner { get; }

    public LibraryImportApplier Applier { get; }

    public LibraryBackupService Backups { get; }

    public ChannelLibraryPersistence Persistence { get; }

    public LibraryTransferService Transfer { get; }

    public string ArchivePath(string fileName = "library.zip") => Path.Combine(DataDirectory, fileName);

    public void Dispose()
    {
        Persistence.Dispose();
        _temp.Dispose();
    }
}
