using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Channels;

/// <summary>
/// Creates the library at startup: stored channels first, then (in Debug builds only) the
/// sample channels when no library file exists yet, then an empty library.
/// </summary>
/// <remarks>
/// An existing but empty library is respected and never re-seeded, because the user may
/// simply have removed every channel. Sample data is only a replacement for a genuinely
/// missing file: a recovered or failed load always starts empty so fictional channels can
/// never hide a data problem. Creating the library never writes to disk.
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

        // A file that existed but could not be read (Recovered/Failed) must never be replaced
        // by sample data in the user's mind or on the next save. Only a truly missing file (or
        // an unknown custom store) may use the development samples.
        if (store.LastLoadStatus is not (StoreLoadStatus.Missing or StoreLoadStatus.Unknown))
        {
            return library;
        }

#if DEBUG
        if (useSeedData)
        {
            // In-memory only. Nothing is written until the user changes the library, and
            // then only into the development data folder.
            library.Replace(DevSeedData.CreateChannels());
        }
#endif

        return library;
    }
}
