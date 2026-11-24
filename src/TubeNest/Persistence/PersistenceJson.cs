using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace TubeNest.Persistence;

/// <summary>Serializer options shared by every persisted document.</summary>
/// <remarks>
/// Property names are camelCase, reads are forgiving (comments and trailing commas are
/// accepted) and unknown properties are ignored, so a newer file does not break an older
/// build. Every file carries its own <c>schemaVersion</c>.
/// </remarks>
public static class PersistenceJson
{
    public static JsonSerializerOptions Default { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,

            // Keep non-ASCII text (accents, non-Latin scripts) readable in the file. HTML
            // sensitive characters are still escaped by this encoder.
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        };

        return options;
    }
}
