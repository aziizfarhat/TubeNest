using System.Collections.ObjectModel;
using System.Collections.Specialized;
using TubeNest.Infrastructure;
using TubeNest.Models;

namespace TubeNest.Services.Channels;

/// <summary>
/// In-memory channel store for Phase 2. Persistence replaces the backing store in Phase 3;
/// the observable surface stays the same so view models do not need to change.
/// </summary>
public sealed class ChannelLibrary : ObservableCollection<Channel>
{
    private bool _suppressNotifications;

    /// <summary>Replaces the whole library and raises a single reset notification.</summary>
    public void Replace(IEnumerable<Channel> channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        var snapshot = channels.ToList();

        _suppressNotifications = true;
        try
        {
            Clear();
            foreach (var channel in snapshot)
            {
                Add(channel);
            }
        }
        finally
        {
            _suppressNotifications = false;
        }

        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        if (_suppressNotifications)
        {
            return;
        }

        UiThreadDiagnostics.AssertOnUiThread("ChannelLibrary");
        base.OnCollectionChanged(e);
    }
}
