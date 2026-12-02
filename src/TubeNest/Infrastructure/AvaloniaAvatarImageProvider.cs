using Avalonia.Media.Imaging;
using TubeNest.Services.Channels;

namespace TubeNest.Infrastructure;

/// <summary>
/// Avalonia implementation of <see cref="IAvatarImageProvider"/>. Images are decoded at roughly
/// twice the largest on-screen avatar size and held in a bounded least-recently-used cache, so a
/// large library neither decodes full-resolution photos nor keeps an unbounded number of bitmaps.
/// </summary>
public sealed class AvaloniaAvatarImageProvider : IAvatarImageProvider, IDisposable
{
    /// <summary>Largest avatar rendered by the shell is 44 px; 2× covers high-DPI displays.</summary>
    private const int DecodeWidth = 96;

    /// <summary>Upper bound on decoded avatars kept in memory.</summary>
    public const int MaxCachedImages = 256;

    private readonly AvatarCache _cache;
    private readonly Dictionary<string, LinkedListNode<CachedImage>> _images =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<CachedImage> _order = new();
    private readonly object _gate = new();

    public AvaloniaAvatarImageProvider(AvatarCache cache)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    /// <summary>Number of decoded images currently cached; exposed for diagnostics and tests.</summary>
    public int CachedCount
    {
        get
        {
            lock (_gate)
            {
                return _images.Count;
            }
        }
    }

    public Bitmap? Get(string? relativePath)
    {
        var path = _cache.Resolve(relativePath);
        if (path is null)
        {
            return null;
        }

        lock (_gate)
        {
            if (_images.TryGetValue(path, out var cached))
            {
                _order.Remove(cached);
                _order.AddFirst(cached);
                return cached.Value.Bitmap;
            }
        }

        var bitmap = Decode(path);

        lock (_gate)
        {
            if (_images.TryGetValue(path, out var raced))
            {
                _order.Remove(raced);
                _order.AddFirst(raced);
                return raced.Value.Bitmap;
            }

            var node = _order.AddFirst(new CachedImage(path, bitmap));
            _images[path] = node;

            while (_images.Count > MaxCachedImages && _order.Last is { } last)
            {
                _order.RemoveLast();
                _images.Remove(last.Value.Path);

                // The evicted bitmap is intentionally not disposed here: a realized card may still
                // hold it until the next layout pass. It becomes collectable as soon as that
                // reference is released, and Dispose() releases everything on shutdown.
            }

            return bitmap;
        }
    }

    private static Bitmap? Decode(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, DecodeWidth, BitmapInterpolationMode.HighQuality);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or ArgumentException or NotSupportedException
                                              or InvalidOperationException)
        {
            // A vanished, locked or corrupted avatar falls back to the letter placeholder.
            return null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var cached in _order)
            {
                cached.Bitmap?.Dispose();
            }

            _images.Clear();
            _order.Clear();
        }
    }

    private sealed record CachedImage(string Path, Bitmap? Bitmap);
}
