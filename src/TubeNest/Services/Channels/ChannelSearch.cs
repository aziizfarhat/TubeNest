using TubeNest.Helpers;
using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>
/// Pure, instant channel search. Matching is case- and accent-insensitive and covers the display
/// name, the handle, the description and the personal notes. Several words are combined with AND,
/// so "space lens" matches a channel only when both words occur somewhere in its text.
/// </summary>
public static class ChannelSearch
{
    /// <summary>
    /// Lowercases, strips Latin accents and Arabic harakat, folds ligatures and collapses
    /// whitespace so two spellings of the same word compare equal. Used by both search and the
    /// name/handle sort keys.
    /// </summary>
    public static string Normalize(string? value) => TextNormalization.NormalizeForSearch(value);

    /// <summary>True when every word of <paramref name="query"/> occurs in the channel text.</summary>
    public static bool Matches(Channel channel, string? query)
    {
        ArgumentNullException.ThrowIfNull(channel);

        var normalizedQuery = Normalize(query);
        if (normalizedQuery.Length == 0)
        {
            return true;
        }

        var haystack = Normalize(string.Join(
            '\n',
            new[]
            {
                channel.DisplayName,
                channel.Handle,
                channel.Metadata?.Handle,
                channel.Description,
                channel.Metadata?.Description,
                channel.CustomNotes,
            }.Where(value => !string.IsNullOrWhiteSpace(value))));

        foreach (var token in normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!haystack.Contains(token, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
