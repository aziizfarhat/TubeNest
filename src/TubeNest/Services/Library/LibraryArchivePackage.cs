using TubeNest.Models;
using TubeNest.Persistence;

namespace TubeNest.Services.Library;

/// <summary>
/// A fully validated archive, extracted into a temporary folder that is deleted with the package.
/// Nothing in this type points at a path taken from the archive: avatar files are staged under
/// generated names and the archive entry names are only dictionary keys.
/// </summary>
public sealed class LibraryArchivePackage : IDisposable
{
    private bool _disposed;

    public LibraryArchivePackage(
        LibraryArchiveManifest manifest,
        IReadOnlyList<Channel> channels,
        CategoryDocument categories,
        LibraryArchiveSettingsDocument? settings,
        IReadOnlyDictionary<string, string> avatarFiles,
        IReadOnlyList<LibraryArchiveWarning> warnings,
        string stagingDirectory)
    {
        Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        Channels = channels ?? throw new ArgumentNullException(nameof(channels));
        Categories = categories ?? throw new ArgumentNullException(nameof(categories));
        Settings = settings;
        AvatarFiles = avatarFiles ?? throw new ArgumentNullException(nameof(avatarFiles));
        Warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
        StagingDirectory = stagingDirectory ?? throw new ArgumentNullException(nameof(stagingDirectory));
    }

    public LibraryArchiveManifest Manifest { get; }

    /// <summary>Repaired channels, sample channels already removed.</summary>
    public IReadOnlyList<Channel> Channels { get; }

    /// <summary>The archive category document, before it is merged with the current built-ins.</summary>
    public CategoryDocument Categories { get; }

    /// <summary>Appearance/view/sort preferences, or <c>null</c> when the archive did not carry any.</summary>
    public LibraryArchiveSettingsDocument? Settings { get; }

    /// <summary>Archive entry name (for example <c>avatars/abc.png</c>) to a staged absolute path.</summary>
    public IReadOnlyDictionary<string, string> AvatarFiles { get; }

    public IReadOnlyList<LibraryArchiveWarning> Warnings { get; }

    /// <summary>Absolute temporary folder owned by this package.</summary>
    public string StagingDirectory { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (Directory.Exists(StagingDirectory))
            {
                Directory.Delete(StagingDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // A leftover temporary folder is harmless and lives under the system temp directory.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
