using Avalonia.Media.Imaging;
using TubeNest.Services.Channels;

namespace TubeNest.Infrastructure;

/// <summary>
/// Avalonia implementation of <see cref="IAvatarImageProvider"/>. Decoded images are cached by
/// absolute path because the shell rebuilds its channel items after every change.
/// </summary>
public sealed class AvaloniaAvatarImageProvider : IAvatarImageProvider, IDisposable
{
    private readonly AvatarCache _cache;
    private readonly Dictionary<string, Bitmap?> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public AvaloniaAvatarImageProvider(AvatarCache cache)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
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
                return cached;
            }
        }

        Bitmap? bitmap;
        try
        {
            using var stream = File.OpenRead(path);
            bitmap = new Bitmap(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or ArgumentException or NotSupportedException
                                              or InvalidOperationException)
        {
            bitmap = null;
        }

        lock (_gate)
        {
            _images[path] = bitmap;
        }

        return bitmap;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var bitmap in _images.Values)
            {
                bitmap?.Dispose();
            }

            _images.Clear();
        }
    }
}
