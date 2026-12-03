using System.IO.Compression;
using System.Text;
using System.Text.Json;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Library;

namespace TubeNest.Tests;

/// <summary>
/// Factories and ZIP helpers for library-archive tests. Archives are written by hand so a test can
/// produce exactly the malformed or hostile input the reader is expected to reject.
/// </summary>
internal static class LibraryArchiveTestSupport
{
    /// <summary>A short but valid PNG header: enough for the magic-byte validator.</summary>
    public static readonly byte[] PngBytes =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
    };

    public static Channel Channel(
        string name,
        string? url = null,
        string? channelId = null,
        string? categoryId = null,
        int sortOrder = 0,
        string? thumbnailPath = null,
        bool isSample = false)
    {
        return new Channel
        {
            Id = Guid.NewGuid(),
            ChannelId = channelId,
            Name = name,
            Handle = "@" + new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(),
            Url = url ?? "https://www.youtube.com/@" + new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(),
            CategoryId = categoryId,
            SortOrder = sortOrder,
            ThumbnailPath = thumbnailPath,
            DateAdded = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            IsSample = isSample,
        };
    }

    /// <summary>An archive category document with every built-in followed by the given customs.</summary>
    public static CategoryDocument CategoriesWith(params Category[] custom)
    {
        var builtIns = TubeNest.Services.Categories.BuiltInCategories.Create();
        return new CategoryDocument
        {
            CategoryOrder = builtIns.Select(category => category.Id)
                .Concat(custom.Select(category => category.Id))
                .ToList(),
            CustomCategories = custom.ToList(),
        };
    }

    public static Category CustomCategory(string id, string baseName, int? sortOrder = null) => new()
    {
        Id = id,
        BaseName = baseName,
        Icon = "tag",
        Color = "#112233",
        // Leave the custom category after every current built-in unless a test pins a position.
        SortOrder = sortOrder ?? TubeNest.Services.Categories.BuiltInCategories.Create().Count,
        IsBuiltIn = false,
    };

    public static LibraryArchiveManifest Manifest(
        int channelCount = 0,
        int categoryCount = 0,
        int avatarCount = 0,
        int formatVersion = LibraryArchiveFormat.CurrentVersion) => new()
    {
        Format = LibraryArchiveFormat.Name,
        FormatVersion = formatVersion,
        AppVersion = "1.2.3",
        ExportedAt = new DateTimeOffset(2026, 5, 4, 12, 30, 0, TimeSpan.Zero),
        ChannelCount = channelCount,
        CategoryCount = categoryCount,
        AvatarCount = avatarCount,
    };

    /// <summary>Writes a well-formed archive and returns its path.</summary>
    public static string WriteArchive(
        string path,
        IReadOnlyList<Channel> channels,
        CategoryDocument? categories = null,
        LibraryArchiveSettingsDocument? settings = null,
        IReadOnlyDictionary<string, byte[]>? avatars = null,
        int formatVersion = LibraryArchiveFormat.CurrentVersion,
        int channelsSchemaVersion = ChannelStore.CurrentSchemaVersion)
    {
        var avatarFiles = avatars ?? new Dictionary<string, byte[]>();
        var document = new ChannelDocument
        {
            SchemaVersion = channelsSchemaVersion,
            Channels = channels.ToList(),
        };

        WriteZip(path, archive =>
        {
            WriteJson(archive, LibraryArchiveFormat.ManifestEntry, Manifest(
                channels.Count,
                categories?.CategoryOrder.Count ?? 0,
                avatarFiles.Count,
                formatVersion));
            WriteJson(archive, LibraryArchiveFormat.ChannelsEntry, document);

            if (categories is not null)
            {
                WriteJson(archive, LibraryArchiveFormat.CategoriesEntry, categories);
            }

            if (settings is not null)
            {
                WriteJson(archive, LibraryArchiveFormat.SettingsEntry, settings);
            }

            foreach (var (name, bytes) in avatarFiles)
            {
                WriteBytes(archive, LibraryArchiveFormat.AvatarsFolder + "/" + name, bytes);
            }
        });

        return path;
    }

    public static void WriteZip(string path, Action<ZipArchive> populate)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        populate(archive);
    }

    public static void WriteJson<T>(ZipArchive archive, string entryName, T value)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var stream = entry.Open();
        JsonSerializer.Serialize(stream, value, PersistenceJson.Default);
    }

    public static void WriteText(ZipArchive archive, string entryName, string text)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(text);
    }

    public static void WriteBytes(ZipArchive archive, string entryName, byte[] bytes)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    public static T ReadJson<T>(ZipArchive archive, string entryName)
    {
        var text = ReadText(archive, entryName);
        return JsonSerializer.Deserialize<T>(text, PersistenceJson.Default)
            ?? throw new InvalidOperationException($"Entry '{entryName}' did not deserialize.");
    }

    public static string ReadText(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName)
            ?? throw new InvalidOperationException($"Entry '{entryName}' is missing.");
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static byte[] ReadBytes(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName)
            ?? throw new InvalidOperationException($"Entry '{entryName}' is missing.");
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>True when any entry's bytes contain the text, used to prove secrets never ship.</summary>
    public static bool ArchiveContainsText(string path, string text)
    {
        using var stream = File.OpenRead(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        foreach (var entry in archive.Entries)
        {
            using var entryStream = entry.Open();
            using var reader = new StreamReader(entryStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            if (reader.ReadToEnd().Contains(text, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<string> EntryNames(string path)
    {
        using var stream = File.OpenRead(path);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        return archive.Entries.Select(entry => entry.FullName).ToList();
    }
}
