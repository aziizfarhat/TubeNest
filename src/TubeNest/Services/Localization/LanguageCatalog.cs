namespace TubeNest.Services.Localization;

/// <summary>
/// A loaded language: its metadata plus the flat key/value string table.
/// </summary>
public sealed class LanguageCatalog
{
    public LanguageCatalog(LanguageInfo info, IReadOnlyDictionary<string, string> strings)
    {
        Info = info ?? throw new ArgumentNullException(nameof(info));
        Strings = strings ?? throw new ArgumentNullException(nameof(strings));
    }

    public LanguageInfo Info { get; }

    public IReadOnlyDictionary<string, string> Strings { get; }
}
