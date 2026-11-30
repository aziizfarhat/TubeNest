namespace TubeNest.Models;

/// <summary>The order in which the channel library is presented.</summary>
/// <remarks>
/// <see cref="Personalized"/> is the only order the user can change (through future drag-and-drop);
/// every other option is a read-only projection and never rewrites <see cref="Channel.SortOrder"/>.
/// </remarks>
public enum ChannelSortOption
{
    Personalized = 0,
    NameAscending = 1,
    NameDescending = 2,
    HandleAscending = 3,
    HandleDescending = 4,
    DateAddedNewest = 5,
    DateAddedOldest = 6,
    Category = 7,
}
