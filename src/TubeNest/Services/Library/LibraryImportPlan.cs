using TubeNest.Models;

namespace TubeNest.Services.Library;

/// <summary>
/// A complete, side-effect-free description of what an import would do. The preview shows it and
/// the applier executes exactly this plan, so what the user confirmed is what is written.
/// </summary>
public sealed class LibraryImportPlan
{
    public required LibraryImportOptions Options { get; init; }

    public required IReadOnlyList<Channel> FinalChannels { get; init; }

    public required IReadOnlyList<Category> FinalCategories { get; init; }

    public required AppSettings FinalSettings { get; init; }

    /// <summary>Final channel id to the archive avatar entry that must be copied for it.</summary>
    public required IReadOnlyDictionary<Guid, string> AvatarEntries { get; init; }

    public required List<LibraryArchiveWarning> Warnings { get; init; }

    public int ImportedChannels { get; init; }

    public int SkippedDuplicates { get; init; }

    public int ReplacedDuplicates { get; init; }

    public int ConflictingChannels { get; init; }

    public int FailedChannels { get; init; }

    public int ImportedCustomCategories { get; init; }

    public int MappedCategories { get; init; }

    public int UnknownCategoryReferences { get; init; }

    public int AvatarsImported { get; init; }

    public int AvatarsSkipped { get; init; }

    /// <summary>Display names of skipped duplicates, capped for a readable report.</summary>
    public IReadOnlyList<string> SkippedChannelNames { get; init; } = Array.Empty<string>();

    /// <summary>Display names of failed records, capped for a readable report.</summary>
    public IReadOnlyList<string> FailedChannelNames { get; init; } = Array.Empty<string>();
}
