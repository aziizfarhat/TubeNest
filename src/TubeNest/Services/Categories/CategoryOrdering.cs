using System.Globalization;
using TubeNest.Models;

namespace TubeNest.Services.Categories;

/// <summary>
/// Applies the selected category sort to a catalog snapshot. Personalized keeps the stored order
/// untouched; the name modes compare the names actually shown to the user, culture-aware and
/// ignoring case and accents, so built-in and custom categories mix correctly.
/// </summary>
public static class CategoryOrdering
{
    private const CompareOptions NameOptions =
        CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static IReadOnlyList<Category> Order(
        IEnumerable<Category> categories,
        CategorySortOption option,
        string? languageCode)
    {
        ArgumentNullException.ThrowIfNull(categories);

        var list = categories.ToList();
        if (option == CategorySortOption.Personalized || list.Count < 2)
        {
            return list;
        }

        var compareInfo = GetCompareInfo(languageCode);
        var descending = option == CategorySortOption.NameDescending;

        list.Sort((left, right) =>
        {
            var result = compareInfo.Compare(
                left.GetDisplayName(languageCode),
                right.GetDisplayName(languageCode),
                NameOptions);

            // A culture-aware comparison can consider two displayed names equal; the stable ID
            // keeps the order deterministic without ever changing the stored personalized order.
            if (result == 0)
            {
                result = string.CompareOrdinal(left.Id, right.Id);
            }

            return descending ? -result : result;
        });

        return list;
    }

    private static CompareInfo GetCompareInfo(string? languageCode)
    {
        try
        {
            var culture = string.IsNullOrWhiteSpace(languageCode)
                ? CultureInfo.CurrentCulture
                : CultureInfo.GetCultureInfo(languageCode);
            return culture.CompareInfo;
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.CurrentCulture.CompareInfo;
        }
    }
}
