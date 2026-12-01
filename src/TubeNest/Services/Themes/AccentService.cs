namespace TubeNest.Services.Themes;

/// <summary>
/// Applies, remembers and persists-in-memory the selected accent. Persistence is handled by
/// the settings view model; this service only keeps the runtime state coherent.
/// </summary>
public sealed class AccentService : IAccentService
{
    private readonly IAccentApplier _applier;

    public AccentService(IAccentApplier applier)
    {
        _applier = applier ?? throw new ArgumentNullException(nameof(applier));
    }

    public string? Current { get; private set; }

    public event EventHandler? Changed;

    public void Apply(string? accentHex)
    {
        if (accentHex is null)
        {
            if (Current is null)
            {
                return;
            }

            Current = null;
            _applier.Reset();
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!AccentColorParser.TryParse(accentHex, out var color))
        {
            throw new ArgumentException(
                $"'{accentHex}' is not a valid accent color. Expected {AccentColorParser.Format}.",
                nameof(accentHex));
        }

        var normalized = AccentColorParser.ToHex(color);
        if (string.Equals(Current, normalized, StringComparison.Ordinal))
        {
            return;
        }

        Current = normalized;
        _applier.Apply(AccentPalette.Create(color));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
