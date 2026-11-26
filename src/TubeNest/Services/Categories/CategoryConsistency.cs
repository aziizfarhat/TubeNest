using TubeNest.Services.Channels;

namespace TubeNest.Services.Categories;

/// <summary>
/// Repairs channel references that point at a category which no longer exists. This can happen
/// when <c>categories.json</c> is hand-edited or a category was removed by an older build.
/// </summary>
public static class CategoryConsistency
{
    public const string InconsistentReferencesReason = "inconsistent-references";

    /// <summary>
    /// Sets <see cref="Models.Channel.CategoryId"/> to <c>null</c> (Uncategorized) for every
    /// channel whose category is missing. Returns how many channels were repaired.
    /// </summary>
    public static int ResetMissingReferences(ChannelLibrary library, CategoryCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(catalog);

        var repaired = 0;
        foreach (var channel in library)
        {
            if (channel.CategoryId is not null && !catalog.Contains(channel.CategoryId))
            {
                channel.CategoryId = null;
                repaired++;
            }
        }

        return repaired;
    }
}
