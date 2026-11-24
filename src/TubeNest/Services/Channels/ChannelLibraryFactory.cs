using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Channels;

/// <summary>
/// Creates the library at startup: stored channels first, then (in Debug builds only) the
/// sample channels when no library file exists yet, then an empty library.
/// </summary>
/// <remarks>
/// An existing but empty library is respected and never re-seeded, because the user may
/// simply have removed every channel. Creating the library never writes to disk; only an
/// actual later change is persisted.
/// </remarks>
public static class ChannelLibraryFactory
{
    public static ChannelLibrary Create(IChannelStore store, bool useSeedData)
    {
        ArgumentNullException.ThrowIfNull(store);

        var library = new ChannelLibrary();
        var stored = store.Load();

        if (stored is not null)
        {
            library.Replace(stored);
            return library;
        }

#if DEBUG
        if (useSeedData)
        {
            // In-memory only. Nothing is written until the user changes the library, and
            // then only into the development data folder.
            library.Replace(DevSeedData.CreateChannels());
        }
#else
        _ = useSeedData;
#endif

        return library;
    }
}
