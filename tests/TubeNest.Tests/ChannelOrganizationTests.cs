using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Search, ordering and category sections as the shell presents them. The pure projections are
/// covered by <see cref="ChannelOrderingTests"/> and <see cref="ChannelSearchTests"/>; these tests
/// prove the view model combines them with navigation, persistence and the empty state.
/// </summary>
public class ChannelOrganizationTests
{
    private sealed class Sample : IDisposable
    {
        public Sample(RecordingSettingsService? settings = null, params Channel[] channels)
        {
            Settings = settings ?? new RecordingSettingsService();
            Library = TestData.CreateLibrary(channels);
            ViewModel = TestData.CreateViewModel(Library, settings: Settings);
        }

        public RecordingSettingsService Settings { get; }

        public ChannelLibrary Library { get; }

        public MainWindowViewModel ViewModel { get; }

        public void Dispose() => ViewModel.Dispose();
    }

    private static Sample CreateSample(RecordingSettingsService? settings = null) => new(
        settings,
        TestData.CreateChannel(
            "Beta",
            BuiltInCategories.ScienceId,
            favorite: true,
            sortOrder: 1,
            handle: "@beta",
            description: "Space telescope"),
        TestData.CreateChannel(
            "alpha",
            BuiltInCategories.ScienceId,
            sortOrder: 0,
            handle: "@alpha",
            notes: "À revoir en janvier"),
        TestData.CreateChannel(
            "Gamma",
            BuiltInCategories.GamingId,
            favorite: true,
            sortOrder: 2,
            handle: "@gamma",
            description: "Échecs et stratégie"),
        TestData.CreateChannel(
            "Delta",
            categoryId: null,
            sortOrder: 3,
            handle: "@delta"),
        TestData.CreateChannel(
            "Echo",
            BuiltInCategories.MusicId,
            sortOrder: 4,
            handle: "@echo",
            description: "Deep house"));

    private static NavigationItemViewModel Navigation(MainWindowViewModel viewModel, NavigationKind kind) =>
        viewModel.PrimaryNavigation.Single(item => item.Kind == kind);

    private static NavigationItemViewModel Category(MainWindowViewModel viewModel, string? categoryId) =>
        viewModel.Categories.Single(item => item.CategoryId == categoryId);

    private static string[] VisibleNames(MainWindowViewModel viewModel) =>
        viewModel.VisibleChannels.Select(channel => channel.DisplayName).ToArray();

    [Theory]
    [InlineData("ALPHA", "alpha")]
    [InlineData("@echo", "Echo")]
    [InlineData("telescope", "Beta")]
    [InlineData("ÉCHECS", "Gamma")]
    [InlineData("janvier", "alpha")]
    public void Search_covers_the_name_handle_description_and_notes(string query, string expected)
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SearchText = query;

        Assert.Equal(new[] { expected }, VisibleNames(viewModel));
        Assert.True(viewModel.IsSearching);
        Assert.True(viewModel.HasSearchText);
    }

    [Fact]
    public void Search_combines_with_the_favorites_filter()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);
        viewModel.SearchText = "gamma";

        Assert.Equal(new[] { "Gamma" }, VisibleNames(viewModel));

        viewModel.SearchText = "alpha";

        Assert.Empty(VisibleNames(viewModel));
        Assert.True(viewModel.IsEmpty);
        Assert.Equal("No channels match", viewModel.EmptyTitle);
    }

    [Fact]
    public void Search_combines_with_a_category_filter()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Category(viewModel, BuiltInCategories.ScienceId).SelectCommand.Execute(null);
        viewModel.SearchText = "beta";

        Assert.Equal(new[] { "Beta" }, VisibleNames(viewModel));

        viewModel.SearchText = "gamma";

        Assert.Empty(VisibleNames(viewModel));
    }

    [Fact]
    public void Clearing_a_search_keeps_the_navigation_filter()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);
        viewModel.SearchText = "gamma";
        Assert.Single(VisibleNames(viewModel));

        viewModel.ClearSearchCommand.Execute(null);

        Assert.Equal(new[] { "Beta", "Gamma" }, VisibleNames(viewModel));
        Assert.False(viewModel.HasSearchText);
        Assert.False(viewModel.IsSearching);
        Assert.False(viewModel.IsEmpty);
    }

    [Fact]
    public void A_search_with_no_match_uses_its_own_empty_state()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SearchText = "quantum";

        Assert.True(viewModel.IsEmpty);
        Assert.True(viewModel.ShowEmptyState);
        Assert.False(viewModel.ShowGrid);
        Assert.False(viewModel.ShowList);
        Assert.Equal("No channels match", viewModel.EmptyTitle);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.EmptyBody));
        Assert.Equal("0 channels", viewModel.HeaderSubtitle);

        viewModel.ClearSearchCommand.Execute(null);

        Assert.False(viewModel.IsEmpty);
        Assert.True(viewModel.ShowGrid);
        Assert.Equal(string.Empty, viewModel.EmptyTitle);
        Assert.Equal("5 channels", viewModel.HeaderSubtitle);
    }

    [Fact]
    public void A_whitespace_query_is_not_a_search()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SearchText = "   ";

        Assert.False(viewModel.HasSearchText);
        Assert.False(viewModel.IsSearching);
        Assert.Equal(5, viewModel.VisibleChannels.Count);
    }

    [Fact]
    public void Search_clears_a_selection_that_is_filtered_out()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;
        var beta = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Beta");
        viewModel.SelectedChannel = beta;

        viewModel.SearchText = "gamma";

        Assert.Null(viewModel.SelectedChannel);
        Assert.False(beta.IsSelected);
    }

    [Fact]
    public void The_header_count_reflects_the_search_results()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SearchText = "gamma";

        Assert.Equal("1 channel", viewModel.HeaderSubtitle);

        viewModel.ClearSearchCommand.Execute(null);

        Assert.Equal("5 channels", viewModel.HeaderSubtitle);
    }

    [Fact]
    public void The_category_sort_builds_sections_in_sidebar_order_with_uncategorized_last()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SortByCategoryCommand.Execute(null);

        Assert.Equal(ChannelSortOption.Category, viewModel.SortOption);
        Assert.True(viewModel.IsSortCategory);
        Assert.Equal(
            new[] { "Gaming", "Science", "Music", "Uncategorized" },
            viewModel.VisibleGroups.Select(group => group.Title));
        Assert.All(viewModel.VisibleGroups, group => Assert.True(group.ShowHeader));
        Assert.Equal(
            new[] { "Gamma" },
            viewModel.VisibleGroups[0].Channels.Select(channel => channel.DisplayName));
        Assert.Equal(
            new[] { "alpha", "Beta" },
            viewModel.VisibleGroups[1].Channels.Select(channel => channel.DisplayName));
        Assert.Equal(
            new[] { "Echo" },
            viewModel.VisibleGroups[2].Channels.Select(channel => channel.DisplayName));
        Assert.Equal(
            new[] { "Delta" },
            viewModel.VisibleGroups[3].Channels.Select(channel => channel.DisplayName));
    }

    [Fact]
    public void The_category_sort_keeps_unknown_categories_visible_before_uncategorized()
    {
        using var sample = new Sample(
            null,
            TestData.CreateChannel("Known", BuiltInCategories.ScienceId, sortOrder: 0),
            TestData.CreateChannel("Orphan", "removed-category", sortOrder: 1),
            TestData.CreateChannel("Loose", categoryId: null, sortOrder: 2));
        var viewModel = sample.ViewModel;

        viewModel.SortByCategoryCommand.Execute(null);

        Assert.Equal(
            new[] { "Science", "removed-category", "Uncategorized" },
            viewModel.VisibleGroups.Select(group => group.Title));
    }

    [Fact]
    public void Search_and_the_category_sort_combine()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;
        viewModel.SortByCategoryCommand.Execute(null);

        viewModel.SearchText = "telescope";

        var group = Assert.Single(viewModel.VisibleGroups);
        Assert.Equal("Science", group.Title);
        Assert.Equal(new[] { "Beta" }, group.Channels.Select(channel => channel.DisplayName));
        Assert.Equal(new[] { "Beta" }, VisibleNames(viewModel));
    }

    [Fact]
    public void A_normal_sort_produces_one_unlabelled_group()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SortByNameAscendingCommand.Execute(null);

        var group = Assert.Single(viewModel.VisibleGroups);
        Assert.Equal(string.Empty, group.Title);
        Assert.False(group.ShowHeader);
        Assert.Equal(new[] { "alpha", "Beta", "Delta", "Echo", "Gamma" }, VisibleNames(viewModel));
        Assert.Equal(viewModel.VisibleChannels, group.Channels);
    }

    [Fact]
    public void The_category_sort_falls_back_to_personalized_outside_all_and_favorites()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SortByCategoryCommand.Execute(null);
        Assert.True(viewModel.IsCategorySortAvailable);

        Category(viewModel, BuiltInCategories.ScienceId).SelectCommand.Execute(null);

        Assert.False(viewModel.IsCategorySortAvailable);
        Assert.Equal(ChannelSortOption.Personalized, viewModel.SortOption);
        Assert.Equal(ChannelSortOption.Personalized, sample.Settings.Current.SortOption);
        Assert.True(viewModel.IsSortPersonalized);
        Assert.Single(viewModel.VisibleGroups);
        Assert.Equal(string.Empty, viewModel.VisibleGroups[0].Title);
        Assert.Equal(new[] { "alpha", "Beta" }, VisibleNames(viewModel));

        viewModel.SortByCategoryCommand.Execute(null);

        Assert.Equal(ChannelSortOption.Personalized, viewModel.SortOption);
    }

    [Fact]
    public void The_category_sort_is_available_for_favorites()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);
        viewModel.SortByCategoryCommand.Execute(null);

        Assert.True(viewModel.IsCategorySortAvailable);
        Assert.Equal(ChannelSortOption.Category, viewModel.SortOption);
        Assert.Equal(
            new[] { "Gaming", "Science" },
            viewModel.VisibleGroups.Select(group => group.Title));
    }

    [Fact]
    public void Every_sort_command_orders_the_visible_channels()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        viewModel.SortByNameAscendingCommand.Execute(null);
        Assert.Equal(new[] { "alpha", "Beta", "Delta", "Echo", "Gamma" }, VisibleNames(viewModel));

        viewModel.SortByNameDescendingCommand.Execute(null);
        Assert.Equal(new[] { "Gamma", "Echo", "Delta", "Beta", "alpha" }, VisibleNames(viewModel));

        viewModel.SortByHandleAscendingCommand.Execute(null);
        Assert.Equal(new[] { "alpha", "Beta", "Delta", "Echo", "Gamma" }, VisibleNames(viewModel));

        viewModel.SortByHandleDescendingCommand.Execute(null);
        Assert.Equal(new[] { "Gamma", "Echo", "Delta", "Beta", "alpha" }, VisibleNames(viewModel));

        viewModel.SortByDateAddedNewestCommand.Execute(null);
        Assert.Equal(new[] { "alpha", "Beta", "Gamma", "Delta", "Echo" }, VisibleNames(viewModel));

        viewModel.SortByDateAddedOldestCommand.Execute(null);
        Assert.Equal(new[] { "alpha", "Beta", "Gamma", "Delta", "Echo" }, VisibleNames(viewModel));

        viewModel.SortPersonalizedCommand.Execute(null);
        Assert.Equal(new[] { "alpha", "Beta", "Gamma", "Delta", "Echo" }, VisibleNames(viewModel));
    }

    [Fact]
    public void Switching_sort_never_rewrites_the_personalized_rank()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;
        var ranks = sample.Library.ToDictionary(channel => channel.Id, channel => channel.SortOrder);

        viewModel.SortByNameDescendingCommand.Execute(null);
        viewModel.SortByHandleDescendingCommand.Execute(null);
        viewModel.SortByDateAddedNewestCommand.Execute(null);
        viewModel.SortByCategoryCommand.Execute(null);

        Assert.All(sample.Library, channel => Assert.Equal(ranks[channel.Id], channel.SortOrder));

        viewModel.SortPersonalizedCommand.Execute(null);

        Assert.Equal(new[] { "alpha", "Beta", "Gamma", "Delta", "Echo" }, VisibleNames(viewModel));
    }

    [Fact]
    public void The_selected_sort_is_persisted_and_restored()
    {
        var settings = new RecordingSettingsService();
        using (var first = CreateSample(settings))
        {
            first.ViewModel.SortByHandleAscendingCommand.Execute(null);

            Assert.Equal(ChannelSortOption.HandleAscending, settings.Current.SortOption);
            Assert.Equal("Handle A–Z", first.ViewModel.SortLabel);
        }

        using var restored = CreateSample(settings);

        Assert.Equal(ChannelSortOption.HandleAscending, restored.ViewModel.SortOption);
        Assert.True(restored.ViewModel.IsSortHandleAscending);
        Assert.Equal("Handle A–Z", restored.ViewModel.SortLabel);
        Assert.Equal(new[] { "alpha", "Beta", "Delta", "Echo", "Gamma" }, VisibleNames(restored.ViewModel));
    }

    [Fact]
    public void The_stored_sort_is_restored_without_writing_on_startup()
    {
        var settings = new RecordingSettingsService(new AppSettings
        {
            SortOption = ChannelSortOption.NameDescending,
        });

        using var sample = CreateSample(settings);

        Assert.Equal(ChannelSortOption.NameDescending, sample.ViewModel.SortOption);
        Assert.Equal(new[] { "Gamma", "Echo", "Delta", "Beta", "alpha" }, VisibleNames(sample.ViewModel));
        Assert.Equal(0, settings.UpdateCount);
    }

    [Fact]
    public void Sort_labels_follow_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(TestData.CreateChannel("Alpha")),
            localization: localization);

        viewModel.SortByCategoryCommand.Execute(null);
        Assert.Equal("Category", viewModel.SortLabel);

        localization.SetLanguage("fr");

        Assert.Equal("Catégorie", viewModel.SortLabel);
        viewModel.SortByNameDescendingCommand.Execute(null);
        Assert.Equal("Nom Z–A", viewModel.SortLabel);
    }

    [Fact]
    public void Category_section_titles_follow_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(
                TestData.CreateChannel("Echo", BuiltInCategories.MusicId, sortOrder: 0),
                TestData.CreateChannel("Alpha", BuiltInCategories.HistoryId, sortOrder: 1)),
            localization: localization);

        viewModel.SortByCategoryCommand.Execute(null);
        Assert.Equal(new[] { "History", "Music" }, viewModel.VisibleGroups.Select(group => group.Title));

        localization.SetLanguage("fr");

        Assert.Equal(new[] { "Histoire", "Musique" }, viewModel.VisibleGroups.Select(group => group.Title));
    }
}
