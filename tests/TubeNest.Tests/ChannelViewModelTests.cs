using TubeNest.Models;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

public class ChannelViewModelTests
{
    [Fact]
    public void Display_name_comes_from_the_channel()
    {
        var channel = TestData.CreateChannel("Deep Field Studios");

        Assert.Equal("Deep Field Studios", new ChannelViewModel(channel).DisplayName);
    }

    [Fact]
    public void Handle_and_favorite_state_are_exposed()
    {
        var channel = TestData.CreateChannel("Alpha", favorite: true, handle: "@alpha");

        var viewModel = new ChannelViewModel(channel);

        Assert.Equal("@alpha", viewModel.Handle);
        Assert.True(viewModel.IsFavorite);
    }

    [Theory]
    [InlineData("Deep Field", "D")]
    [InlineData("orbital notes", "O")]
    [InlineData("7 days of code", "7")]
    [InlineData("  - Atlas of Empires", "A")]
    [InlineData("L'Atelier", "L")]
    [InlineData("", "")]
    [InlineData("---", "")]
    public void Initial_is_the_first_letter_or_digit_in_upper_case(string name, string expected)
    {
        var viewModel = new ChannelViewModel(TestData.CreateChannel(name));

        Assert.Equal(expected, viewModel.Initial);
    }

    [Fact]
    public void Initial_uses_the_metadata_name_when_the_user_name_is_empty()
    {
        var channel = TestData.CreateChannel(string.Empty);
        channel.Metadata = new ChannelMetadata { Name = "Metadata name" };

        Assert.Equal("M", new ChannelViewModel(channel).Initial);
    }

    [Fact]
    public void Selection_is_false_by_default_and_observable()
    {
        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"));
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.False(viewModel.IsSelected);

        viewModel.IsSelected = true;

        Assert.True(viewModel.IsSelected);
        Assert.Contains(nameof(ChannelViewModel.IsSelected), changed);
    }

    [Fact]
    public void Category_name_is_assigned_by_the_parent_and_observable()
    {
        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"));
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.Equal(string.Empty, viewModel.CategoryName);

        viewModel.CategoryName = "Science";

        Assert.Equal("Science", viewModel.CategoryName);
        Assert.Contains(nameof(ChannelViewModel.CategoryName), changed);
    }

    [Fact]
    public void Null_channel_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ChannelViewModel(null!));
    }
}
