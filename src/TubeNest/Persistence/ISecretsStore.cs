using TubeNest.Models;

namespace TubeNest.Persistence;

/// <summary>Loads and saves credentials from the dedicated secrets file.</summary>
public interface ISecretsStore
{
    /// <summary>Returns the stored secrets, or empty secrets when nothing usable exists.</summary>
    AppSecrets Load();

    Task SaveAsync(AppSecrets secrets, CancellationToken cancellationToken = default);

    /// <summary>How the most recent <see cref="Load"/> ended.</summary>
    StoreLoadStatus LastLoadStatus => StoreLoadStatus.Unknown;
}
