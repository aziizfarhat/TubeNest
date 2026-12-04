namespace TubeNest.Models;

/// <summary>
/// A topic used to organise channels. Categories are referenced by their stable
/// <see cref="Id"/> only, so displayed names can change without touching channels.
/// </summary>
public sealed class Category
{
    /// <summary>Stable identifier, independent of the displayed name (for example <c>gaming</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Mandatory base name, used when no translation exists for the active language.</summary>
    public string BaseName { get; set; } = string.Empty;

    /// <summary>Optional translations keyed by language code (<c>en</c>, <c>fr</c>).</summary>
    public Dictionary<string, string> Translations { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Icon key, resolved by the UI in a later phase.</summary>
    public string? Icon { get; set; }

    /// <summary>Accent color for custom categories, as <c>#RRGGBB</c>. Assigned in Phase 4.</summary>
    public string? Color { get; set; }

    public int SortOrder { get; set; }

    public bool IsBuiltIn { get; set; }

    /// <summary>
    /// Name shown for <paramref name="languageCode"/>: the translation when present and
    /// non-empty, otherwise the base language for a regional code (<c>fr-CA</c> → <c>fr</c>),
    /// otherwise <see cref="BaseName"/>.
    /// </summary>
    public string GetDisplayName(string? languageCode)
    {
        if (!string.IsNullOrWhiteSpace(languageCode))
        {
            var candidate = languageCode.Trim();
            while (candidate.Length > 0)
            {
                if (Translations.TryGetValue(candidate, out var translated) &&
                    !string.IsNullOrWhiteSpace(translated))
                {
                    return translated;
                }

                var separator = candidate.LastIndexOf('-');
                if (separator < 0)
                {
                    separator = candidate.LastIndexOf('_');
                }

                if (separator <= 0)
                {
                    break;
                }

                candidate = candidate[..separator];
            }
        }

        return BaseName;
    }
}
