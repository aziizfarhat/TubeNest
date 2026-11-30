using System.Globalization;
using System.Text;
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
    /// Lowercases, strips diacritics and collapses whitespace so two spellings of the same word
    /// compare equal. Used by both search and the name/handle sort keys.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        var normalized = builder.ToString().Normalize(NormalizationForm.FormC);

        // FormD leaves a few common ligatures intact, so fold them explicitly.
        normalized = normalized
            .Replace("œ", "oe", StringComparison.Ordinal)
            .Replace("æ", "ae", StringComparison.Ordinal)
            .Replace("ø", "o", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);

        return string.Join(
            ' ',
            normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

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
