using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>On-disk shape of <c>secrets.json</c>. Intentionally not merged into settings.</summary>
public sealed class SecretsDocument
{
    public int SchemaVersion { get; set; } = SecretsStore.CurrentSchemaVersion;

    /// <summary>YouTube Data API key. Never written to <c>settings.json</c>.</summary>
    public string? YoutubeApiKey { get; set; }

    public static SecretsDocument From(AppSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        return new SecretsDocument
        {
            SchemaVersion = SecretsStore.CurrentSchemaVersion,
            YoutubeApiKey = string.IsNullOrWhiteSpace(secrets.YoutubeApiKey) ? null : secrets.YoutubeApiKey.Trim(),
        };
    }

    public AppSecrets ToSecrets() => new()
    {
        YoutubeApiKey = string.IsNullOrWhiteSpace(YoutubeApiKey) ? null : YoutubeApiKey.Trim(),
    };
}
