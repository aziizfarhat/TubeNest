using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class NavigationItemViewModelTests
{
    [Fact]
    public void Stores_its_kind_and_category_id()
    {
        var item = new NavigationItemViewModel(NavigationKind.Category, "gaming", _ => { });

        Assert.Equal(NavigationKind.Category, item.Kind);
        Assert.Equal("gaming", item.CategoryId);
    }

    [Fact]
    public void Uncategorized_entries_have_no_category_id()
    {
        var item = new NavigationItemViewModel(NavigationKind.Category, null, _ => { });

        Assert.Null(item.CategoryId);
    }

    [Fact]
    public void Select_command_reports_the_item_itself()
    {
        NavigationItemViewModel? reported = null;
        var item = new NavigationItemViewModel(NavigationKind.Favorites, null, selected => reported = selected);

        item.SelectCommand.Execute(null);

        Assert.Same(item, reported);
    }

    [Fact]
    public void Select_command_can_be_executed_repeatedly()
    {
        var calls = 0;
        var item = new NavigationItemViewModel(NavigationKind.AllChannels, null, _ => calls++);

        item.SelectCommand.Execute(null);
        item.SelectCommand.Execute(null);

        Assert.Equal(2, calls);
    }

    [Fact]
    public void Display_name_count_and_selection_are_observable()
    {
        var item = new NavigationItemViewModel(NavigationKind.AllChannels, null, _ => { });
        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        item.DisplayName = "All Channels";
        item.Count = 12;
        item.IsSelected = true;

        Assert.Equal("All Channels", item.DisplayName);
        Assert.Equal(12, item.Count);
        Assert.True(item.IsSelected);
        Assert.Contains(nameof(NavigationItemViewModel.DisplayName), changed);
        Assert.Contains(nameof(NavigationItemViewModel.Count), changed);
        Assert.Contains(nameof(NavigationItemViewModel.IsSelected), changed);
    }

    [Fact]
    public void Null_callback_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new NavigationItemViewModel(NavigationKind.AllChannels, null, null!));
    }
}
