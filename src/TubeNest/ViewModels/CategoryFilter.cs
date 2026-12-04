using TubeNest.Helpers;

namespace TubeNest.ViewModels;

/// <summary>
/// Filters category options for the searchable picker. Matching ignores case and accents so a
/// user can type "education" to find "Éducation".
/// </summary>
public static class CategoryFilter
{
    /// <summary>Options whose localized name contains the query, preserving the source order.</summary>
    public static IReadOnlyList<ChannelCategoryOption> Filter(
        IEnumerable<ChannelCategoryOption> options,
        string? query)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(query))
        {
            return options.ToList();
        }

        var needle = Normalize(query);
        return options
            .Where(option => Normalize(option.Name).Contains(needle, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>True when <paramref name="name"/> matches <paramref name="query"/>.</summary>
    public static bool Matches(string? name, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return Normalize(name ?? string.Empty)
            .Contains(Normalize(query), StringComparison.Ordinal);
    }

    /// <summary>Lower-cases and strips Latin accents and Arabic harakat for comparison.</summary>
    private static string Normalize(string value) => TextNormalization.NormalizeForSearch(value);
}
