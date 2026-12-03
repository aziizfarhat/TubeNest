using TubeNest.Models;
using TubeNest.Persistence;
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
    public void French_uses_the_singular_for_zero_channels()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(localization: localization);

        Assert.Equal("0 channels", viewModel.HeaderSubtitle);

        localization.SetLanguage("fr");

        Assert.Equal("0 chaîne", viewModel.HeaderSubtitle);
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

    [Fact]
    public void Custom_categories_are_editable_and_appear_before_uncategorized()
    {
        var catalog = TestData.CreateCatalog();
        var custom = new Category
        {
            Id = "custom-photo",
            BaseName = "Photography",
            Icon = "tag",
            Color = "#112233",
            Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
        };
        Assert.True(catalog.Add(custom));

        using var viewModel = TestData.CreateViewModel(catalog: catalog);

        var item = Category(viewModel, custom.Id);
        Assert.Equal("Photography", item.DisplayName);
        Assert.True(item.CanEdit);
        Assert.True(item.CanDelete);
        Assert.True(item.CanReorder);
        Assert.False(item.IsBuiltIn);
        Assert.True(item.HasColor);
        Assert.Null(viewModel.Categories[^1].CategoryId);
    }

    [Fact]
    public void Built_in_categories_can_be_reordered_but_not_renamed_or_deleted()
    {
        using var viewModel = TestData.CreateViewModel();
        var item = Category(viewModel, BuiltInCategories.GamingId);

        Assert.True(item.CanReorder);
        Assert.True(item.IsBuiltIn);
        Assert.False(item.CanEdit);
        Assert.False(item.CanDelete);
        Assert.Null(item.EditCommand);
        Assert.Null(item.DeleteCommand);
    }

    [Fact]
    public void Uncategorized_cannot_be_reordered_or_edited()
    {
        using var viewModel = TestData.CreateViewModel();
        var item = Category(viewModel, null);

        Assert.False(item.CanReorder);
        Assert.False(item.CanEdit);
        Assert.False(item.CanDelete);
        Assert.True(item.IsUncategorized);
    }

    [Fact]
    public void Uncategorized_uses_the_folder_icon_in_the_sidebar_and_picker()
    {
        using var viewModel = TestData.CreateViewModel();

        var sidebar = Category(viewModel, null);
        Assert.Equal(CategoryIcons.UncategorizedKey, sidebar.IconKey);

        var options = viewModel.CreateCategoryOptions();
        var uncategorized = options[^1];
        Assert.True(uncategorized.IsUncategorized);
        Assert.Equal(CategoryIcons.UncategorizedKey, uncategorized.IconKey);
        Assert.True(uncategorized.HasIcon);
    }

    [Fact]
    public void Category_picker_options_carry_their_category_icon()
    {
        using var viewModel = TestData.CreateViewModel();

        var science = viewModel.CreateCategoryOptions()
            .Single(option => option.Id == BuiltInCategories.ScienceId);

        Assert.Equal("flask", science.IconKey);
        Assert.False(science.IsUncategorized);
    }

    [Fact]
    public void Category_sections_show_their_icon_and_uncategorized_uses_the_folder()
    {
        using var viewModel = TestData.CreateViewModel(
            TestData.CreateLibrary(
                TestData.CreateChannel("Echo", BuiltInCategories.ScienceId, sortOrder: 0),
                TestData.CreateChannel("Delta", categoryId: null, sortOrder: 1)));

        viewModel.SortByCategoryCommand.Execute(null);

        var science = viewModel.VisibleGroups.Single(group => group.Title == "Science");
        Assert.Equal("flask", science.IconKey);
        Assert.True(science.HasIcon);
        Assert.False(science.IsUncategorized);

        var uncategorized = viewModel.VisibleGroups.Single(group => group.IsUncategorized);
        Assert.Equal(CategoryIcons.UncategorizedKey, uncategorized.IconKey);
        Assert.True(uncategorized.HasIcon);

        var header = viewModel.GridRows.Single(row => row.IsHeader && row.HeaderText == "Science");
        Assert.Equal("flask", header.IconKey);
        Assert.True(header.HasIcon);
    }

    [Fact]
    public void Adding_a_category_rebuilds_the_sidebar_and_keeps_the_selection()
    {
        var catalog = TestData.CreateCatalog();
        using var viewModel = TestData.CreateViewModel(catalog: catalog);
        Category(viewModel, BuiltInCategories.GamingId).SelectCommand.Execute(null);

        Assert.True(catalog.Add(new Category { Id = "custom-new", BaseName = "New topic" }));

        Assert.Equal(BuiltInCategories.Create().Count + 2, viewModel.Categories.Count);
        Assert.Equal("custom-new", viewModel.Categories[^2].CategoryId);
        Assert.Equal(BuiltInCategories.GamingId, viewModel.SelectedNavigation.CategoryId);
        Assert.True(Category(viewModel, BuiltInCategories.GamingId).IsSelected);
    }

    [Fact]
    public void Editing_a_category_updates_its_sidebar_label_in_place()
    {
        var catalog = TestData.CreateCatalog();
        var custom = new Category { Id = "custom-photo", BaseName = "Photography" };
        Assert.True(catalog.Add(custom));
        using var viewModel = TestData.CreateViewModel(catalog: catalog);
        Category(viewModel, custom.Id).SelectCommand.Execute(null);

        custom.BaseName = "Cameras";
        catalog.NotifyChanged();

        Assert.Equal("Cameras", Category(viewModel, custom.Id).DisplayName);
        Assert.Equal("Cameras", viewModel.HeaderTitle);
        Assert.Equal(custom.Id, viewModel.SelectedNavigation.CategoryId);
    }

    [Fact]
    public void Deleting_the_selected_category_falls_back_to_all_channels()
    {
        var catalog = TestData.CreateCatalog();
        var custom = new Category { Id = "custom-photo", BaseName = "Photography" };
        Assert.True(catalog.Add(custom));
        using var viewModel = TestData.CreateViewModel(catalog: catalog);
        Category(viewModel, custom.Id).SelectCommand.Execute(null);

        Assert.True(catalog.Remove(custom.Id));

        Assert.DoesNotContain(viewModel.Categories, item => item.CategoryId == custom.Id);
        Assert.Equal(NavigationKind.AllChannels, viewModel.SelectedNavigation.Kind);
        Assert.True(viewModel.PrimaryNavigation[0].IsSelected);
    }

    [Fact]
    public void A_custom_category_name_follows_a_live_language_change()
    {
        var catalog = TestData.CreateCatalog();
        Assert.True(catalog.Add(new Category
        {
            Id = "custom-photo",
            BaseName = "Photography",
            Translations = new Dictionary<string, string> { ["fr"] = "Photographie" },
        }));

        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(catalog: catalog, localization: localization);

        Assert.Equal("Photography", Category(viewModel, "custom-photo").DisplayName);

        localization.SetLanguage("fr");

        Assert.Equal("Photographie", Category(viewModel, "custom-photo").DisplayName);
    }

    [Fact]
    public void Add_category_raises_the_requested_event()
    {
        using var viewModel = TestData.CreateViewModel();
        var raised = 0;
        viewModel.AddCategoryRequested += (_, _) => raised++;

        viewModel.AddCategoryCommand.Execute(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Edit_and_delete_commands_raise_the_category_requested_event()
    {
        var catalog = TestData.CreateCatalog();
        Assert.True(catalog.Add(new Category { Id = "custom-photo", BaseName = "Photography" }));
        using var viewModel = TestData.CreateViewModel(catalog: catalog);

        string? edited = null;
        string? deleted = null;
        viewModel.EditCategoryRequested += (_, args) => edited = args.CategoryId;
        viewModel.DeleteCategoryRequested += (_, args) => deleted = args.CategoryId;

        Category(viewModel, "custom-photo").EditCommand!.Execute(null);
        Category(viewModel, "custom-photo").DeleteCommand!.Execute(null);

        Assert.Equal("custom-photo", edited);
        Assert.Equal("custom-photo", deleted);
    }

    /// <summary>A view model wired to a real manager over a recording store.</summary>
    private sealed class ManagerSample : IDisposable
    {
        public ManagerSample(params Channel[] channels)
        {
            Temp = new TempDirectory();
            Library = TestData.CreateLibrary(channels);
            Persistence = new ChannelLibraryPersistence(Library, Store);
            Persistence.Activate();
            Manager = new ChannelManager(
                Library,
                TestData.CreateCatalog(),
                Persistence,
                new AvatarCache(Temp.Path));
            ViewModel = TestData.CreateViewModel(Library, channelManager: Manager);
        }

        public TempDirectory Temp { get; }

        public ChannelLibrary Library { get; }

        public FakeChannelStore Store { get; } = new();

        public ChannelLibraryPersistence Persistence { get; }

        public ChannelManager Manager { get; }

        public MainWindowViewModel ViewModel { get; }

        public void Dispose()
        {
            ViewModel.Dispose();
            Persistence.Dispose();
            Temp.Dispose();
        }
    }

    [Fact]
    public void Channel_management_is_announced_only_when_a_manager_is_available()
    {
        using var without = TestData.CreateViewModel();
        Assert.False(without.CanManageChannels);

        using var with = new ManagerSample(TestData.CreateChannel("Alpha"));
        Assert.True(with.ViewModel.CanManageChannels);
    }

    [Fact]
    public void Add_channel_raises_the_requested_event()
    {
        using var sample = new ManagerSample(TestData.CreateChannel("Alpha"));
        var raised = 0;
        sample.ViewModel.AddChannelRequested += (_, _) => raised++;

        sample.ViewModel.AddChannelCommand.Execute(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Channel_actions_raise_events_carrying_the_channel_id()
    {
        var channel = TestData.CreateChannel("Alpha");
        using var sample = new ManagerSample(channel);
        var item = sample.ViewModel.VisibleChannels.Single();

        var opened = Guid.Empty;
        var copied = Guid.Empty;
        var edited = Guid.Empty;
        var category = Guid.Empty;
        var deleted = Guid.Empty;
        sample.ViewModel.OpenChannelRequested += (_, args) => opened = args.ChannelId;
        sample.ViewModel.CopyChannelUrlRequested += (_, args) => copied = args.ChannelId;
        sample.ViewModel.EditChannelRequested += (_, args) => edited = args.ChannelId;
        sample.ViewModel.ChangeChannelCategoryRequested += (_, args) => category = args.ChannelId;
        sample.ViewModel.DeleteChannelRequested += (_, args) => deleted = args.ChannelId;

        item.OpenCommand.Execute(null);
        item.CopyUrlCommand.Execute(null);
        item.EditCommand.Execute(null);
        item.ChangeCategoryCommand.Execute(null);
        item.DeleteCommand.Execute(null);

        Assert.Equal(channel.Id, opened);
        Assert.Equal(channel.Id, copied);
        Assert.Equal(channel.Id, edited);
        Assert.Equal(channel.Id, category);
        Assert.Equal(channel.Id, deleted);
    }

    [Fact]
    public void Toggling_favorite_goes_through_the_manager_and_refreshes_the_lists()
    {
        var channel = TestData.CreateChannel("Alpha");
        using var sample = new ManagerSample(channel);
        var item = sample.ViewModel.VisibleChannels.Single();
        Assert.False(channel.IsFavorite);

        item.ToggleFavoriteCommand.Execute(null);

        Assert.True(channel.IsFavorite);
        Assert.Equal(1, Navigation(sample.ViewModel, NavigationKind.Favorites).Count);

        Navigation(sample.ViewModel, NavigationKind.Favorites).SelectCommand.Execute(null);

        Assert.Equal(new[] { "Alpha" }, sample.ViewModel.VisibleChannels.Select(view => view.DisplayName));
    }

    [Fact]
    public void Sample_channels_cannot_be_favorited_from_the_shell()
    {
        var sample = TestData.CreateChannel("Sample");
        sample.IsSample = true;
        using var context = new ManagerSample(sample);

        var item = context.ViewModel.VisibleChannels.Single();
        Assert.False(item.ToggleFavoriteCommand.CanExecute(null));

        item.ToggleFavoriteCommand.Execute(null);

        Assert.False(sample.IsFavorite);
    }

    [Fact]
    public void Category_search_filters_by_displayed_name_case_and_accents()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(localization: localization);

        viewModel.CategorySearchText = "HIST";
        Assert.Equal(new[] { "History" }, viewModel.VisibleCategories.Select(item => item.DisplayName));

        localization.SetLanguage("fr");
        viewModel.CategorySearchText = "actualites";
        Assert.Equal(new[] { "Actualités" }, viewModel.VisibleCategories.Select(item => item.DisplayName));
    }

    [Fact]
    public void Category_search_keeps_the_selected_category_when_it_is_filtered_out()
    {
        using var viewModel = TestData.CreateViewModel();
        var history = Category(viewModel, BuiltInCategories.HistoryId);
        history.SelectCommand.Execute(null);

        viewModel.CategorySearchText = "mus";

        Assert.DoesNotContain(history, viewModel.VisibleCategories);
        Assert.Same(history, viewModel.SelectedNavigation);
        Assert.True(history.IsSelected);

        viewModel.CategorySearchText = string.Empty;

        Assert.Contains(history, viewModel.VisibleCategories);
        Assert.Same(history, viewModel.SelectedNavigation);
    }

    [Fact]
    public void Category_search_keeps_uncategorized_only_when_it_matches_and_always_last()
    {
        using var viewModel = TestData.CreateViewModel();
        var uncategorized = Category(viewModel, null);

        viewModel.CategorySearchText = "uncat";

        Assert.Same(uncategorized, viewModel.VisibleCategories[^1]);
        Assert.Single(viewModel.VisibleCategories);

        viewModel.CategorySearchText = "mus";

        Assert.DoesNotContain(viewModel.VisibleCategories, item => item.IsUncategorized);
    }

    [Fact]
    public void Category_search_has_a_localized_placeholder_and_empty_state()
    {
        var localization = TestData.CreateLocalization();
        using var viewModel = TestData.CreateViewModel(localization: localization);

        viewModel.CategorySearchText = "no-such-category";

        Assert.True(viewModel.HasCategorySearchText);
        Assert.True(viewModel.IsCategorySearching);
        Assert.True(viewModel.ShowCategorySearchEmptyState);
        Assert.Empty(viewModel.VisibleCategories);

        localization.SetLanguage("fr");

        Assert.Equal("Aucune catégorie correspondante", localization.Get("Nav.CategorySearchNoResults"));

        viewModel.CategorySearchText = string.Empty;

        Assert.False(viewModel.ShowCategorySearchEmptyState);
        Assert.NotEmpty(viewModel.VisibleCategories);
    }

    [Fact]
    public void Category_search_disables_reordering_with_an_explanation()
    {
        using var viewModel = TestData.CreateViewModel();
        var history = Category(viewModel, BuiltInCategories.HistoryId);
        Assert.True(history.CanReorder);

        viewModel.CategorySearchText = "his";

        Assert.False(history.CanReorder);
        Assert.False(string.IsNullOrWhiteSpace(history.ReorderTooltip));

        viewModel.CategorySearchText = string.Empty;

        Assert.True(history.CanReorder);
    }

    [Fact]
    public void Find_channel_and_the_category_options_expose_the_managed_data()
    {
        var channel = TestData.CreateChannel("Alpha", BuiltInCategories.ScienceId);
        using var sample = new ManagerSample(channel);
        var viewModel = sample.ViewModel;

        Assert.Same(channel, viewModel.FindChannel(channel.Id));
        Assert.Null(viewModel.FindChannel(Guid.NewGuid()));

        var options = viewModel.CreateCategoryOptions();

        Assert.Equal("Uncategorized", options[^1].Name);
        Assert.Null(options[^1].Id);
        Assert.Contains(options, option => option.Id == BuiltInCategories.ScienceId);
    }
}
