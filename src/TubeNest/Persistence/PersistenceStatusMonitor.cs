using TubeNest.Infrastructure;
using TubeNest.Services.Categories;

namespace TubeNest.Persistence;

/// <summary>
/// Aggregates the save state of the library, categories and settings for the shell. It is the
/// single source of the persistent "changes are not saved" banner and of the retry action, and
/// it exposes the non-blocking notices produced by a recovered settings or secrets file.
/// </summary>
public sealed class PersistenceStatusMonitor : IDisposable
{
    private readonly ChannelLibraryPersistence _channels;
    private readonly CategoryManager _categories;
    private readonly SettingsService _settings;
    private readonly StartupLoadReport _report;
    private readonly IUiDispatcher _dispatcher;
    private bool _disposed;

    public PersistenceStatusMonitor(
        ChannelLibraryPersistence channels,
        CategoryManager categories,
        SettingsService settings,
        StartupLoadReport report,
        IUiDispatcher dispatcher)
    {
        _channels = channels ?? throw new ArgumentNullException(nameof(channels));
        _categories = categories ?? throw new ArgumentNullException(nameof(categories));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _report = report ?? throw new ArgumentNullException(nameof(report));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

        _channels.SaveStateChanged += OnSourceChanged;
        _categories.SaveStateChanged += OnSourceChanged;
        _settings.SaveStateChanged += OnSourceChanged;
    }

    /// <summary>True when any store has an in-memory change that has not reached the disk.</summary>
    public bool HasUnsavedChanges =>
        _channels.HasUnsavedChanges || _categories.HasUnsavedChanges || _settings.HasUnsavedChanges;

    /// <summary>True when a save is impossible because a file could not be loaded.</summary>
    public bool IsWriteBlocked =>
        _channels.IsWriteBlocked || _categories.IsWriteBlocked || _settings.IsWriteBlocked;

    /// <summary>The most recent save failure, or <c>null</c> when everything reached the disk.</summary>
    public Exception? LastError => _channels.LastError ?? _categories.LastError ?? _settings.LastError;

    /// <summary>Localized notice keys for repaired or unreadable non-blocking stores.</summary>
    public IReadOnlyList<string> NoticeKeys => _report.NoticeKeys();

    /// <summary>Raised on the UI thread when any store's save state changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Queues the latest full snapshot of every unsaved store again.</summary>
    public async Task RetryAsync(CancellationToken cancellationToken = default)
    {
        await Task.WhenAll(
                _channels.RetryAsync(cancellationToken),
                _categories.RetryAsync(cancellationToken),
                _settings.RetryAsync(cancellationToken))
            .ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _channels.SaveStateChanged -= OnSourceChanged;
        _categories.SaveStateChanged -= OnSourceChanged;
        _settings.SaveStateChanged -= OnSourceChanged;
    }

    private void OnSourceChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        // Persistence writes finish on a worker thread; the shell's bound properties must change
        // on the UI thread. The dispatcher handles the inline test case too.
        FireAndForget.Run(
            () => _dispatcher.InvokeAsync(() =>
            {
                if (!_disposed)
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }),
            "persistence-state");
    }
}
