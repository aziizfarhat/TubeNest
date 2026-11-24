namespace TubeNest.Models;

/// <summary>
/// Credentials kept in <c>secrets.json</c>, deliberately separate from the preferences in
/// <c>settings.json</c>. The YouTube API key is reserved here; its settings UI arrives in
/// a later phase.
/// </summary>
public sealed record AppSecrets
{
    /// <summary>YouTube Data API key, or <c>null</c> when not configured.</summary>
    public string? YoutubeApiKey { get; init; }
}
