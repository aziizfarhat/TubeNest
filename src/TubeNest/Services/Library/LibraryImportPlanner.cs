using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;

namespace TubeNest.Services.Library;

/// <summary>
/// Computes what an import would change without touching the library, the catalog, the settings or
/// the disk. The plan is deterministic for a package, the current state and a set of options.
/// </summary>
public sealed class LibraryImportPlanner
{
    private const int MaxReportedNames = 100;

    private readonly ChannelLibrary _library;
    private readonly CategoryCatalog _catalog;
    private readonly ISettingsService _settings;

    public LibraryImportPlanner(
        ChannelLibrary library,
        CategoryCatalog catalog,
        ISettingsService settings)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public LibraryImportPlan Plan(LibraryArchivePackage package, LibraryImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(options);

        var warnings = new List<LibraryArchiveWarning>(package.Warnings);
        var categoryPlan = BuildCategoryPlan(package, options, warnings);
        var channelPlan = BuildChannelPlan(package, options, categoryPlan, warnings);

        var finalSettings = options.ImportAppearance && package.Settings is not null
            ? package.Settings.ApplyTo(
                _settings.Current,
                includeViewAndSort: options.Mode == LibraryImportMode.Replace,
                warnings: warnings)
            : _settings.Current;

        var failed = warnings
            .Where(warning => warning.Code == LibraryArchiveWarningCode.RejectedChannels)
            .Sum(warning => warning.Count);

        return new LibraryImportPlan
        {
            Options = options,
            FinalChannels = channelPlan.Channels,
            FinalCategories = categoryPlan.Categories,
            FinalSettings = finalSettings,
            AvatarEntries = channelPlan.Avatars,
            Warnings = warnings,
            ImportedChannels = channelPlan.Imported,
            SkippedDuplicates = channelPlan.Skipped,
            ReplacedDuplicates = channelPlan.Replaced,
            ConflictingChannels = channelPlan.Conflicting,
            FailedChannels = failed,
            ImportedCustomCategories = categoryPlan.ImportedCustom,
            MappedCategories = categoryPlan.Mapped,
            UnknownCategoryReferences = categoryPlan.UnknownReferences,
            AvatarsImported = channelPlan.Avatars.Count,
            AvatarsSkipped = channelPlan.AvatarsSkipped,
            SkippedChannelNames = channelPlan.SkippedNames,
            FailedChannelNames = channelPlan.FailedNames,
        };
    }

    private CategoryPlan BuildCategoryPlan(
        LibraryArchivePackage package,
        LibraryImportOptions options,
        List<LibraryArchiveWarning> warnings)
    {
        var builtIns = BuiltInCategories.Create();
        var archiveCatalog = CategoryCatalogFactory.Create(builtIns, package.Categories).Catalog;
        var archiveCategories = archiveCatalog.Categories;

        var currentById = _catalog.Categories.ToDictionary(category => category.Id, StringComparer.Ordinal);
        var currentByName = new Dictionary<string, Category>(StringComparer.Ordinal);
        foreach (var category in _catalog.Categories)
        {
            var key = NormalizeName(category.BaseName);
            if (key.Length > 0)
            {
                currentByName.TryAdd(key, category);
            }
        }

        var final = new List<Category>();
        var finalById = new Dictionary<string, Category>(StringComparer.Ordinal);
        var finalByName = new Dictionary<string, Category>(StringComparer.Ordinal);
        var archiveToFinal = new Dictionary<string, string?>(StringComparer.Ordinal);
        var importedCustom = 0;
        var mapped = 0;

        if (options.Mode == LibraryImportMode.Merge)
        {
            foreach (var category in _catalog.Categories)
            {
                var clone = CloneCategory(category);
                final.Add(clone);
                finalById[clone.Id] = clone;
                var key = NormalizeName(clone.BaseName);
                if (key.Length > 0)
                {
                    finalByName.TryAdd(key, clone);
                }
            }
        }

        foreach (var archiveCategory in archiveCategories)
        {
            if (archiveCategory.IsBuiltIn)
            {
                if (currentById.TryGetValue(archiveCategory.Id, out var current))
                {
                    archiveToFinal[archiveCategory.Id] = current.Id;
                    if (options.Mode == LibraryImportMode.Replace && !finalById.ContainsKey(current.Id))
                    {
                        AddFinal(CloneCategory(current));
                    }
                }
                else
                {
                    archiveToFinal[archiveCategory.Id] = null;
                    warnings.Add(new LibraryArchiveWarning(
                        LibraryArchiveWarningCode.UnknownBuiltInCategory,
                        archiveCategory.Id));
                }

                continue;
            }

            // Custom category: prefer the same ID, then the same base name. A match maps the
            // imported channels to the existing category instead of creating a duplicate.
            if (currentById.TryGetValue(archiveCategory.Id, out var sameId))
            {
                archiveToFinal[archiveCategory.Id] = sameId.Id;
                if (options.Mode == LibraryImportMode.Replace && !finalById.ContainsKey(sameId.Id))
                {
                    AddFinal(CloneCategory(archiveCategory));
                }

                continue;
            }

            var nameKey = NormalizeName(archiveCategory.BaseName);
            if (currentByName.TryGetValue(nameKey, out var sameName))
            {
                archiveToFinal[archiveCategory.Id] = sameName.Id;
                mapped++;
                continue;
            }

            if (finalByName.TryGetValue(nameKey, out var alreadyAdded))
            {
                archiveToFinal[archiveCategory.Id] = alreadyAdded.Id;
                mapped++;
                continue;
            }

            var clone = CloneCategory(archiveCategory);
            clone.SortOrder = final.Count;
            AddFinal(clone);
            archiveToFinal[archiveCategory.Id] = clone.Id;
            importedCustom++;
        }

        // Replace must still expose every built-in the current app ships, even when the archive
        // predates some of them.
        foreach (var builtIn in builtIns)
        {
            if (!finalById.ContainsKey(builtIn.Id))
            {
                AddFinal(CloneCategory(builtIn));
            }
        }

        for (var index = 0; index < final.Count; index++)
        {
            final[index].SortOrder = index;
        }

        return new CategoryPlan(
            final,
            archiveToFinal,
            finalById.Keys.ToHashSet(StringComparer.Ordinal),
            importedCustom,
            mapped);

        void AddFinal(Category category)
        {
            category.SortOrder = final.Count;
            final.Add(category);
            finalById[category.Id] = category;
            var key = NormalizeName(category.BaseName);
            if (key.Length > 0)
            {
                finalByName.TryAdd(key, category);
            }
        }
    }

    private ChannelPlan BuildChannelPlan(
        LibraryArchivePackage package,
        LibraryImportOptions options,
        CategoryPlan categoryPlan,
        List<LibraryArchiveWarning> warnings)
    {
        var final = new List<Channel>();
        var byChannelId = new Dictionary<string, Channel>(StringComparer.Ordinal);
        var byUrl = new Dictionary<string, Channel>(StringComparer.Ordinal);
        var usedIds = new HashSet<Guid>();
        var archiveSeen = new HashSet<string>(StringComparer.Ordinal);
        var avatars = new Dictionary<Guid, string>();
        var skippedNames = new List<string>();
        var failedNames = new List<string>();

        var nextRank = 0;
        if (options.Mode == LibraryImportMode.Merge)
        {
            foreach (var channel in _library.Where(channel => !channel.IsSample))
            {
                var clone = ChannelCopy.Clone(channel);
                final.Add(clone);
                usedIds.Add(clone.Id);
                Index(clone);
                nextRank = Math.Max(nextRank, clone.SortOrder + 1);
            }
        }

        var imported = 0;
        var skipped = 0;
        var replaced = 0;
        var conflicting = 0;
        var avatarsSkipped = 0;

        var ordered = package.Channels
            .Select((channel, index) => (Channel: channel, Index: index))
            .OrderBy(item => item.Channel.SortOrder)
            .ThenBy(item => item.Index)
            .Select(item => item.Channel)
            .ToList();

        foreach (var source in ordered)
        {
            var importedChannel = ChannelCopy.Clone(source);
            importedChannel.CategoryId = MapCategory(source.CategoryId, categoryPlan, warnings);
            importedChannel.ThumbnailPath = null;
            importedChannel.IsAvatarAutomatic = false;

            var identity = IdentityOf(importedChannel);
            var archiveDuplicate = identity.Length > 0 && !archiveSeen.Add(identity);
            if (archiveDuplicate)
            {
                conflicting++;
            }

            var existing = FindExisting(importedChannel);

            if (existing is not null)
            {
                if (options.DuplicateStrategy == LibraryDuplicateStrategy.KeepExisting)
                {
                    skipped++;
                    AddName(skippedNames, source.DisplayName);
                    continue;
                }

                ChannelCopy.CopyValues(existing, importedChannel);
                existing.CategoryId = importedChannel.CategoryId;
                existing.ThumbnailPath = null;
                existing.IsAvatarAutomatic = false;
                replaced++;
                MapAvatar(source.ThumbnailPath, existing.Id);
                continue;
            }

            if (importedChannel.Id == Guid.Empty || !usedIds.Add(importedChannel.Id))
            {
                importedChannel.Id = Guid.NewGuid();
                usedIds.Add(importedChannel.Id);
            }

            importedChannel.SortOrder = nextRank++;
            final.Add(importedChannel);
            Index(importedChannel);
            imported++;
            MapAvatar(source.ThumbnailPath, importedChannel.Id);
        }

        return new ChannelPlan(
            final,
            avatars,
            imported,
            skipped,
            replaced,
            conflicting,
            avatarsSkipped,
            skippedNames,
            failedNames);

        void Index(Channel channel)
        {
            var channelId = NormalizeChannelId(channel.ChannelId);
            if (channelId.Length > 0)
            {
                byChannelId.TryAdd(channelId, channel);
            }

            var url = NormalizeUrl(channel.Url);
            if (url.Length > 0)
            {
                byUrl.TryAdd(url, channel);
            }
        }

        Channel? FindExisting(Channel candidate)
        {
            var channelId = NormalizeChannelId(candidate.ChannelId);
            if (channelId.Length > 0 && byChannelId.TryGetValue(channelId, out var byId))
            {
                return byId;
            }

            var url = NormalizeUrl(candidate.Url);
            if (url.Length > 0 && byUrl.TryGetValue(url, out var byUrlMatch))
            {
                return byUrlMatch;
            }

            return null;
        }

        void MapAvatar(string? archivePath, Guid channelId)
        {
            if (string.IsNullOrWhiteSpace(archivePath))
            {
                return;
            }

            var key = NormalizeArchivePath(archivePath);
            if (key.Length > 0 && package.AvatarFiles.ContainsKey(key))
            {
                avatars[channelId] = key;
                return;
            }

            avatarsSkipped++;
            warnings.Add(new LibraryArchiveWarning(
                LibraryArchiveWarningCode.MissingAvatar,
                archivePath));
        }
    }

    private string? MapCategory(
        string? categoryId,
        CategoryPlan categoryPlan,
        List<LibraryArchiveWarning> warnings)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
        {
            return null;
        }

        var id = categoryId.Trim();

        if (categoryPlan.FinalIds.Contains(id))
        {
            return id;
        }

        if (categoryPlan.ArchiveToFinal.TryGetValue(id, out var mapped))
        {
            return mapped;
        }

        warnings.Add(new LibraryArchiveWarning(
            LibraryArchiveWarningCode.UnknownBuiltInCategory,
            id));
        categoryPlan.UnknownReferences++;
        return null;
    }

    private static string IdentityOf(Channel channel)
    {
        var channelId = NormalizeChannelId(channel.ChannelId);
        if (channelId.Length > 0)
        {
            return channelId;
        }

        var url = NormalizeUrl(channel.Url);
        return url.Length > 0 ? url : string.Empty;
    }

    private static string NormalizeChannelId(string? channelId) =>
        string.IsNullOrWhiteSpace(channelId) ? string.Empty : channelId.Trim();

    private static string NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var parsed = YouTubeUrlParser.Parse(url);
        return parsed.IsSuccess
            ? parsed.Channel!.NormalizedUrl
            : url.Trim().TrimEnd('/').ToLowerInvariant();
    }

    private static string NormalizeArchivePath(string path) =>
        path.Trim().Replace('\\', '/').TrimStart('/');

    private static string NormalizeName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? string.Empty : ChannelSearch.Normalize(name);

    private static void AddName(List<string> names, string? name)
    {
        if (names.Count < MaxReportedNames)
        {
            names.Add(string.IsNullOrWhiteSpace(name) ? "—" : name);
        }
    }

    private static Category CloneCategory(Category category) => new()
    {
        Id = category.Id,
        BaseName = category.BaseName,
        Translations = new Dictionary<string, string>(category.Translations, StringComparer.OrdinalIgnoreCase),
        Icon = category.Icon,
        Color = category.Color,
        SortOrder = category.SortOrder,
        IsBuiltIn = category.IsBuiltIn,
    };

    private sealed record CategoryPlan(
        IReadOnlyList<Category> Categories,
        IReadOnlyDictionary<string, string?> ArchiveToFinal,
        IReadOnlySet<string> FinalIds,
        int ImportedCustom,
        int Mapped)
    {
        public int UnknownReferences { get; set; }
    }

    private sealed record ChannelPlan(
        IReadOnlyList<Channel> Channels,
        IReadOnlyDictionary<Guid, string> Avatars,
        int Imported,
        int Skipped,
        int Replaced,
        int Conflicting,
        int AvatarsSkipped,
        IReadOnlyList<string> SkippedNames,
        IReadOnlyList<string> FailedNames);
}
