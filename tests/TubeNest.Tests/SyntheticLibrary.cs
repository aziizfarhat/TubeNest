using TubeNest.Models;
using TubeNest.Services.Categories;

namespace TubeNest.Tests;

/// <summary>
/// Deterministic test-only data generator. It is compiled into the test assembly and is never
/// referenced by the application, so no synthetic channel can reach a Release build.
/// </summary>
internal static class SyntheticLibrary
{
    private static readonly DateTimeOffset BaseDate =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<Category> CreateCategories(int extraCategories)
    {
        var categories = BuiltInCategories.Create().ToList();
        for (var index = 0; index < extraCategories; index++)
        {
            categories.Add(new Category
            {
                Id = $"custom-synthetic-{index:D3}",
                BaseName = $"Synthetic {index:D3}",
                Icon = "tag",
                Color = "#334455",
                SortOrder = categories.Count,
                IsBuiltIn = false,
            });
        }

        return categories;
    }

    public static IReadOnlyList<Channel> CreateChannels(int count, IReadOnlyList<Category> categories)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(categories);

        var channels = new List<Channel>(count);
        for (var index = 0; index < count; index++)
        {
            var category = categories.Count == 0 ? null : categories[index % categories.Count];
            channels.Add(new Channel
            {
                Id = Guid.NewGuid(),
                ChannelId = $"UCsynthetic{index:D8}",
                Name = $"Channel {index:D4}",
                Handle = $"@synthetic{index:D4}",
                Url = $"https://www.youtube.com/@synthetic{index:D4}",
                CategoryId = category?.Id,
                SortOrder = index,
                DateAdded = BaseDate.AddMinutes(index),
            });
        }

        return channels;
    }
}
