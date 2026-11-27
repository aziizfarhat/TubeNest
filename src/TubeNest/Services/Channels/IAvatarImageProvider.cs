using Avalonia.Media.Imaging;

namespace TubeNest.Services.Channels;

/// <summary>
/// Loads a cached avatar for display. Kept behind an interface so view-model tests can run
/// without decoding images, and so the cache stays platform-neutral.
/// </summary>
public interface IAvatarImageProvider
{
    /// <summary>Decoded avatar, or <c>null</c> when the path is missing, unsafe or unreadable.</summary>
    Bitmap? Get(string? relativePath);
}
