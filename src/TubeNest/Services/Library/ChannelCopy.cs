using TubeNest.Models;

namespace TubeNest.Services.Library;

/// <summary>Deep copies a channel so planning and exporting never mutate the live library.</summary>
internal static class ChannelCopy
{
    public static Channel Clone(Channel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new Channel
        {
            Id = source.Id,
            ChannelId = source.ChannelId,
            Name = source.Name,
            Handle = source.Handle,
            Url = source.Url,
            Description = source.Description,
            ThumbnailPath = source.ThumbnailPath,
            IsAvatarAutomatic = source.IsAvatarAutomatic,
            CategoryId = source.CategoryId,
            IsFavorite = source.IsFavorite,
            SortOrder = source.SortOrder,
            DateAdded = source.DateAdded,
            CustomNotes = source.CustomNotes,
            Metadata = CloneMetadata(source.Metadata),
            IsSample = source.IsSample,
        };
    }

    /// <summary>
    /// Copies every user-visible value from <paramref name="source"/> onto an existing channel,
    /// keeping its identity and rank. Used by the "replace with imported" duplicate strategy.
    /// </summary>
    public static void CopyValues(Channel target, Channel source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);

        target.ChannelId = source.ChannelId;
        target.Name = source.Name;
        target.Handle = source.Handle;
        target.Url = source.Url;
        target.Description = source.Description;
        target.ThumbnailPath = source.ThumbnailPath;
        target.IsAvatarAutomatic = source.IsAvatarAutomatic;
        target.CategoryId = source.CategoryId;
        target.IsFavorite = source.IsFavorite;
        target.DateAdded = source.DateAdded;
        target.CustomNotes = source.CustomNotes;
        target.Metadata = CloneMetadata(source.Metadata);
    }

    private static ChannelMetadata? CloneMetadata(ChannelMetadata? source) => source is null
        ? null
        : new ChannelMetadata
        {
            ChannelId = source.ChannelId,
            Name = source.Name,
            Handle = source.Handle,
            Description = source.Description,
            AvatarUrl = source.AvatarUrl,
            CanonicalUrl = source.CanonicalUrl,
            RetrievedAt = source.RetrievedAt,
        };
}

/// <summary>Deep copies a category so planning and rollback never share mutable state.</summary>
internal static class CategoryCopy
{
    public static Category Clone(Category source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new Category
        {
            Id = source.Id,
            BaseName = source.BaseName,
            Translations = new Dictionary<string, string>(source.Translations, StringComparer.OrdinalIgnoreCase),
            Icon = source.Icon,
            Color = source.Color,
            SortOrder = source.SortOrder,
            IsBuiltIn = source.IsBuiltIn,
        };
    }
}
