using Avalonia.Input;

namespace TubeNest.Helpers;

/// <summary>
/// The single drag payload used by channel drag-and-drop. The value is a private application
/// format containing newline-separated GUIDs in visible order; a one-item drag uses the same shape
/// as a group drag so the two paths cannot drift apart.
/// </summary>
public static class ChannelDragPayload
{
    /// <summary>Private application format carrying the channel IDs.</summary>
    public static readonly DataFormat<string> Format =
        DataFormat.CreateStringApplicationFormat("tubenest.channel-ids");

    /// <summary>Builds the payload once from the authoritative dragged selection.</summary>
    public static DataTransfer Create(IEnumerable<Guid> channelIds)
    {
        ArgumentNullException.ThrowIfNull(channelIds);

        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(Format, Serialize(channelIds)));
        return data;
    }

    /// <summary>Serializes IDs as newline-separated GUIDs, preserving order and dropping duplicates.</summary>
    public static string Serialize(IEnumerable<Guid> channelIds)
    {
        ArgumentNullException.ThrowIfNull(channelIds);

        var seen = new HashSet<Guid>();
        var lines = new List<string>();
        foreach (var id in channelIds)
        {
            if (seen.Add(id))
            {
                lines.Add(id.ToString("D"));
            }
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Reads and validates the payload. Malformed entries are ignored, duplicates keep their first
    /// position, and an absent or empty payload yields an empty list rather than a partial value.
    /// </summary>
    public static bool TryRead(IDataTransfer? transfer, out IReadOnlyList<Guid> channelIds)
    {
        channelIds = Array.Empty<Guid>();
        if (transfer is null)
        {
            return false;
        }

        var payload = transfer.TryGetValue(Format);
        if (string.IsNullOrWhiteSpace(payload))
        {
            return false;
        }

        var parsed = Parse(payload);
        channelIds = parsed;
        return parsed.Count > 0;
    }

    /// <summary>Parses the newline-separated GUID text without touching any UI state.</summary>
    public static IReadOnlyList<Guid> Parse(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return Array.Empty<Guid>();
        }

        var seen = new HashSet<Guid>();
        var ids = new List<Guid>();
        foreach (var line in payload.Split('\n'))
        {
            var text = line.Trim();
            if (!Guid.TryParse(text, out var id) || !seen.Add(id))
            {
                continue;
            }

            ids.Add(id);
        }

        return ids;
    }
}
