using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class MainWindowViewModelTests
{
    /// <summary>A view model plus the mutable library behind it.</summary>
    private sealed class Sample : IDisposable
    {
        public Sample(ChannelLibrary library)
        {
            Library = library;
            ViewModel = TestData.CreateViewModel(library);
        }

        public ChannelLibrary Library { get; }

        public MainWindowViewModel ViewModel { get; }

        public void Dispose() => ViewModel.Dispose();
    }

    private static Sample CreateSample() => new(TestData.CreateLibrary(
        TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, favorite: true, sortOrder: 1),
        TestData.CreateChannel("Beta", BuiltInCategories.ScienceId, sortOrder: 0),
        TestData.CreateChannel("Gamma", BuiltInCategories.GamingId, favorite: true, sortOrder: 2),
        TestData.CreateChannel("Delta", categoryId: null, sortOrder: 3)));

    private static NavigationItemViewModel Navigation(MainWindowViewModel viewModel, NavigationKind kind) =>
        viewModel.PrimaryNavigation.Single(item => item.Kind == kind);

    private static NavigationItemViewModel Category(MainWindowViewModel viewModel, string? categoryId) =>
        viewModel.Categories.Single(item => item.CategoryId == categoryId);

    [Fact]
    public void Starts_on_all_channels_with_every_channel_visible()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Assert.Equal(NavigationKind.AllChannels, viewModel.SelectedNavigation.Kind);
        Assert.True(viewModel.PrimaryNavigation[0].IsSelected);
        Assert.False(viewModel.PrimaryNavigation[1].IsSelected);
        Assert.Equal(new[] { "Beta", "Alpha", "Gamma", "Delta" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));
    }

    [Fact]
    public void Categories_are_the_built_ins_followed_by_uncategorized()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Assert.Equal(BuiltInCategories.Create().Count + 1, viewModel.Categories.Count);
        Assert.Null(viewModel.Categories[^1].CategoryId);
        Assert.All(viewModel.Categories.Take(viewModel.Categories.Count - 1),
            item => Assert.NotNull(item.CategoryId));
    }

    [Fact]
    public void Counts_cover_all_channels_favorites_and_categories()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Assert.Equal(4, Navigation(viewModel, NavigationKind.AllChannels).Count);
        Assert.Equal(2, Navigation(viewModel, NavigationKind.Favorites).Count);
        Assert.Equal(2, Category(viewModel, BuiltInCategories.ScienceId).Count);
        Assert.Equal(1, Category(viewModel, BuiltInCategories.GamingId).Count);
        Assert.Equal(1, Category(viewModel, null).Count);
        Assert.Equal(0, Category(viewModel, BuiltInCategories.MusicId).Count);
    }

    [Fact]
    public void Selecting_favorites_filters_the_visible_channels()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);

        Assert.Equal(NavigationKind.Favorites, viewModel.SelectedNavigation.Kind);
        Assert.Equal(new[] { "Alpha", "Gamma" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));
        Assert.All(viewModel.VisibleChannels, channel => Assert.True(channel.IsFavorite));
        Assert.False(viewModel.PrimaryNavigation[0].IsSelected);
        Assert.True(viewModel.PrimaryNavigation[1].IsSelected);
        Assert.Equal("Favorites", viewModel.HeaderTitle);
    }

    [Fact]
    public void Selecting_a_category_filters_by_its_stable_id()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Category(viewModel, BuiltInCategories.ScienceId).SelectCommand.Execute(null);

        Assert.Equal(new[] { "Beta", "Alpha" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));
        Assert.Equal("Science", viewModel.HeaderTitle);
        Assert.True(Category(viewModel, BuiltInCategories.ScienceId).IsSelected);
    }

    [Fact]
    public void Uncategorized_entry_shows_channels_without_a_category()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Category(viewModel, null).SelectCommand.Execute(null);

        Assert.Equal(new[] { "Delta" },
            viewModel.VisibleChannels.Select(channel => channel.DisplayName));
        Assert.Equal("Uncategorized", viewModel.HeaderTitle);
    }

    [Fact]
    public void Header_reports_the_visible_count_with_plural_rules()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Only"));
        using var viewModel = TestData.CreateViewModel(library);

        Assert.Equal("1 channel", viewModel.HeaderSubtitle);

        library.Add(TestData.CreateChannel("Second"));

        Assert.Equal("2 channels", viewModel.HeaderSubtitle);
    }

    [Fact]
    public void Header_title_and_subtitle_follow_the_active_language()
    {
        var library = TestData.CreateLibrary(
            TestData.CreateChannel("Atlas", BuiltInCategories.HistoryId));
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(library, localization: localization);

        Assert.Equal("All Channels", viewModel.HeaderTitle);
        Assert.Equal("1 channel", viewModel.HeaderSubtitle);

        localization.SetLanguage("fr");

        Assert.Equal("Toutes les chaînes", viewModel.HeaderTitle);
        Assert.Equal("1 chaîne", viewModel.HeaderSubtitle);
        Assert.Equal("Histoire", viewModel.VisibleChannels.Single().CategoryName);
    }

    [Fact]
    public void Navigation_labels_follow_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(localization: localization);

        Assert.Equal("Favorites", Navigation(viewModel, NavigationKind.Favorites).DisplayName);
        Assert.Equal("Uncategorized", Category(viewModel, null).DisplayName);
        Assert.Equal("History", Category(viewModel, BuiltInCategories.HistoryId).DisplayName);

        localization.SetLanguage("fr");

        Assert.Equal("Favoris", Navigation(viewModel, NavigationKind.Favorites).DisplayName);
        Assert.Equal("Sans catégorie", Category(viewModel, null).DisplayName);
        Assert.Equal("Histoire", Category(viewModel, BuiltInCategories.HistoryId).DisplayName);
    }

    [Fact]
    public void Grid_is_the_default_view_and_the_switch_toggles_the_presentation()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        Assert.Equal(LibraryViewMode.Grid, viewModel.ViewMode);
        Assert.True(viewModel.IsGridView);
        Assert.False(viewModel.IsListView);
        Assert.True(viewModel.ShowGrid);
        Assert.False(viewModel.ShowList);

        viewModel.SetListViewCommand.Execute(null);

        Assert.Equal(LibraryViewMode.List, viewModel.ViewMode);
        Assert.False(viewModel.IsGridView);
        Assert.True(viewModel.IsListView);
        Assert.False(viewModel.ShowGrid);
        Assert.True(viewModel.ShowList);

        viewModel.SetGridViewCommand.Execute(null);

        Assert.True(viewModel.IsGridView);
        Assert.True(viewModel.ShowGrid);
        Assert.False(viewModel.ShowList);
    }

    [Fact]
    public void The_stored_default_view_is_restored_on_startup()
    {
        var settings = new RecordingSettingsService(new AppSettings
        {
            DefaultView = LibraryViewMode.List,
        });

        using var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(TestData.CreateChannel("Alpha")),
            settings: settings);

        Assert.Equal(LibraryViewMode.List, viewModel.ViewMode);
        Assert.True(viewModel.IsListView);
        Assert.True(viewModel.ShowList);
        Assert.False(viewModel.ShowGrid);
    }

    [Fact]
    public void Switching_the_view_persists_it_as_the_default()
    {
        var settings = new RecordingSettingsService();
        using var viewModel = TestData.CreateViewModel(settings: settings);

        viewModel.SetListViewCommand.Execute(null);

        Assert.Equal(LibraryViewMode.List, settings.Current.DefaultView);
    }

    [Fact]
    public void Empty_library_exposes_the_empty_state_instead_of_the_views()
    {
        using var viewModel = TestData.CreateViewModel(TestData.CreateLibrary());

        Assert.True(viewModel.IsEmpty);
        Assert.True(viewModel.ShowEmptyState);
        Assert.False(viewModel.ShowGrid);
        Assert.False(viewModel.ShowList);
        Assert.Empty(viewModel.VisibleChannels);
        Assert.Equal("Your library is empty", viewModel.EmptyTitle);
        Assert.Equal("0 channels", viewModel.HeaderSubtitle);
    }

    [Fact]
    public void Empty_favorites_and_categories_use_their_own_messages()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId));
        using var viewModel = TestData.CreateViewModel(library);

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);
        Assert.True(viewModel.IsEmpty);
        Assert.Equal("No favorites yet", viewModel.EmptyTitle);

        Category(viewModel, BuiltInCategories.MusicId).SelectCommand.Execute(null);
        Assert.True(viewModel.IsEmpty);
        Assert.Equal("Nothing in this category", viewModel.EmptyTitle);
    }

    [Fact]
    public void Empty_state_messages_follow_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(localization: localization);

        Assert.Equal("Your library is empty", viewModel.EmptyTitle);

        localization.SetLanguage("fr");

        Assert.Equal("Votre bibliothèque est vide", viewModel.EmptyTitle);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.EmptyBody));
    }

    [Fact]
    public void Selection_is_shared_and_cleared_when_it_leaves_the_filter()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        var alpha = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Alpha");
        viewModel.SelectedChannel = alpha;

        Assert.True(alpha.IsSelected);

        Category(viewModel, BuiltInCategories.GamingId).SelectCommand.Execute(null);

        Assert.Null(viewModel.SelectedChannel);
        Assert.False(alpha.IsSelected);
    }

    [Fact]
    public void Selection_survives_a_navigation_change_that_still_contains_it()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        var alpha = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Alpha");
        viewModel.SelectedChannel = alpha;

        Navigation(viewModel, NavigationKind.Favorites).SelectCommand.Execute(null);

        Assert.Same(alpha, viewModel.SelectedChannel);
        Assert.True(alpha.IsSelected);
    }

    [Fact]
    public void Only_one_channel_is_selected_at_a_time()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        var alpha = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Alpha");
        var beta = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Beta");

        viewModel.SelectedChannel = alpha;
        viewModel.SelectedChannel = beta;

        Assert.False(alpha.IsSelected);
        Assert.True(beta.IsSelected);
        Assert.Same(beta, viewModel.SelectedChannel);
    }

    [Fact]
    public void Adding_a_channel_refreshes_the_visible_set_and_counts()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        sample.Library.Add(TestData.CreateChannel("Epsilon", BuiltInCategories.MusicId, sortOrder: 4));

        Assert.Equal(5, viewModel.VisibleChannels.Count);
        Assert.Equal(5, Navigation(viewModel, NavigationKind.AllChannels).Count);
        Assert.Equal(1, Category(viewModel, BuiltInCategories.MusicId).Count);
        Assert.Equal("5 channels", viewModel.HeaderSubtitle);
    }

    [Fact]
    public void Replacing_the_library_keeps_the_selection_when_the_channel_survives()
    {
        var alpha = TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId, favorite: true);
        var library = TestData.CreateLibrary(alpha, TestData.CreateChannel("Beta"));
        using var viewModel = TestData.CreateViewModel(library);

        viewModel.SelectedChannel = viewModel.VisibleChannels.Single(channel => channel.DisplayName == "Alpha");

        library.Replace(new[] { alpha, TestData.CreateChannel("Gamma") });

        Assert.NotNull(viewModel.SelectedChannel);
        Assert.Equal("Alpha", viewModel.SelectedChannel!.DisplayName);
        Assert.True(viewModel.SelectedChannel.IsSelected);
        Assert.Equal(2, viewModel.VisibleChannels.Count);
    }

    [Fact]
    public void Replacing_the_library_clears_a_selection_that_no_longer_exists()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Alpha"));
        using var viewModel = TestData.CreateViewModel(library);
        viewModel.SelectedChannel = viewModel.VisibleChannels.Single();

        library.Replace(new[] { TestData.CreateChannel("Beta") });

        Assert.Null(viewModel.SelectedChannel);
        Assert.Equal("Beta", viewModel.VisibleChannels.Single().DisplayName);
    }

    [Fact]
    public void Reselecting_the_current_navigation_item_is_a_no_op()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;

        var raised = 0;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainWindowViewModel.SelectedNavigation))
            {
                raised++;
            }
        };

        Navigation(viewModel, NavigationKind.AllChannels).SelectCommand.Execute(null);

        Assert.Equal(0, raised);
        Assert.Equal(4, viewModel.VisibleChannels.Count);
    }

    [Fact]
    public void Open_settings_raises_the_requested_event()
    {
        using var sample = CreateSample();
        var viewModel = sample.ViewModel;
        var raised = 0;
        viewModel.SettingsRequested += (_, _) => raised++;

        viewModel.OpenSettingsCommand.Execute(null);
        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Equal(2, raised);
    }

    [Fact]
    public void Development_seed_flag_is_exposed()
    {
        using var seeded = TestData.CreateViewModel(isDevelopmentSeed: true);
        using var production = TestData.CreateViewModel();

        Assert.True(seeded.IsDevelopmentSeed);
        Assert.False(production.IsDevelopmentSeed);
    }

    [Fact]
    public void Dispose_stops_listening_to_library_and_language_changes()
    {
        var library = TestData.CreateLibrary(TestData.CreateChannel("Alpha"));
        var localization = TestData.CreateLocalization();
        var viewModel = TestData.CreateViewModel(library, localization: localization);

        viewModel.Dispose();

        library.Add(TestData.CreateChannel("Beta"));
        localization.SetLanguage("fr");

        Assert.Single(viewModel.VisibleChannels);
        Assert.Equal("All Channels", viewModel.HeaderTitle);
        Assert.Equal("All Channels", viewModel.PrimaryNavigation[0].DisplayName);
    }

    [Fact]
    public void Dispose_is_idempotent()
    {
        using var viewModel = TestData.CreateViewModel();

        viewModel.Dispose();
        viewModel.Dispose();
    }
}
