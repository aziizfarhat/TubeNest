using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Loads and saves user preferences.</summary>
public interface ISettingsStore
{
    /// <summary>Returns the stored settings, or defaults when nothing usable exists.</summary>
    AppSettings Load();

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
