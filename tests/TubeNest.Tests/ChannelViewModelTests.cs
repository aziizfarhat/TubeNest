using Avalonia.Media;
using Avalonia.Media.Imaging;
using TubeNest.Models;
using TubeNest.Services.Channels;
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

    [Fact]
    public void Display_name_and_handle_direction_follow_the_text()
    {
        var latin = new ChannelViewModel(TestData.CreateChannel("Deep Field", handle: "@deep"));
        Assert.Equal(FlowDirection.LeftToRight, latin.DisplayNameFlowDirection);
        Assert.Equal(FlowDirection.LeftToRight, latin.HandleFlowDirection);

        var arabic = new ChannelViewModel(
            TestData.CreateChannel("قرية الجدة", handle: "@قريةالجدة"));
        Assert.Equal(FlowDirection.RightToLeft, arabic.DisplayNameFlowDirection);
        Assert.Equal(FlowDirection.RightToLeft, arabic.HandleFlowDirection);

        var noHandle = new ChannelViewModel(TestData.CreateChannel("Alpha"));
        Assert.Equal(FlowDirection.LeftToRight, noHandle.HandleFlowDirection);
    }

    [Fact]
    public void Category_direction_follows_the_category_name_and_notifies()
    {
        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"));
        Assert.Equal(FlowDirection.LeftToRight, viewModel.CategoryNameFlowDirection);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        viewModel.CategoryName = "ثقافة";

        Assert.Equal(FlowDirection.RightToLeft, viewModel.CategoryNameFlowDirection);
        Assert.Contains(nameof(ChannelViewModel.CategoryNameFlowDirection), changed);
    }

    [Fact]
    public void Refreshing_text_updates_direction_after_a_metadata_import()
    {
        var channel = TestData.CreateChannel("Placeholder");
        var viewModel = new ChannelViewModel(channel);
        Assert.Equal(FlowDirection.LeftToRight, viewModel.DisplayNameFlowDirection);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        channel.Name = "قناة";
        channel.Handle = "@قناة";
        viewModel.RefreshLocalizedText();

        Assert.Equal(FlowDirection.RightToLeft, viewModel.DisplayNameFlowDirection);
        Assert.Equal(FlowDirection.RightToLeft, viewModel.HandleFlowDirection);
        Assert.Contains(nameof(ChannelViewModel.DisplayNameFlowDirection), changed);
        Assert.Contains(nameof(ChannelViewModel.HandleFlowDirection), changed);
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

    private sealed class RecordingInteraction : IChannelInteraction
    {
        public List<string> Calls { get; } = new();

        public void Open(ChannelViewModel channel) => Calls.Add("open");

        public void CopyUrl(ChannelViewModel channel) => Calls.Add("copy");

        public void Edit(ChannelViewModel channel) => Calls.Add("edit");

        public void ChangeCategory(ChannelViewModel channel) => Calls.Add("category");

        public void ToggleFavorite(ChannelViewModel channel) => Calls.Add("favorite");

        public void Delete(ChannelViewModel channel) => Calls.Add("delete");

        public void RefreshMetadata(ChannelViewModel channel) => Calls.Add("refresh");

        public void MoveUp(ChannelViewModel channel) => Calls.Add("move-up");

        public void MoveDown(ChannelViewModel channel) => Calls.Add("move-down");
    }

    private sealed class StubAvatarProvider : IAvatarImageProvider
    {
        public string? RequestedPath { get; private set; }

        public Bitmap? Get(string? relativePath)
        {
            RequestedPath = relativePath;
            return null;
        }
    }

    [Theory]
    [InlineData(false, "Add to favorites")]
    [InlineData(true, "Remove from favorites")]
    public void The_favorite_action_label_reflects_the_current_state(bool favorite, string expected)
    {
        var viewModel = new ChannelViewModel(
            TestData.CreateChannel("Alpha", favorite: favorite),
            localization: TestData.CreateLocalization());

        Assert.Equal(expected, viewModel.FavoriteActionLabel);
    }

    [Fact]
    public void The_favorite_action_label_follows_language_changes()
    {
        var localization = TestData.CreateLocalization();
        var viewModel = new ChannelViewModel(
            TestData.CreateChannel("Alpha", favorite: true),
            localization: localization);

        localization.SetLanguage("fr");
        viewModel.RefreshLocalizedText();

        Assert.Equal("Retirer des favoris", viewModel.FavoriteActionLabel);
    }

    [Fact]
    public void Every_context_menu_command_calls_the_shell_interaction()
    {
        var interaction = new RecordingInteraction();
        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"), interaction);

        viewModel.OpenCommand.Execute(null);
        viewModel.CopyUrlCommand.Execute(null);
        viewModel.EditCommand.Execute(null);
        viewModel.ChangeCategoryCommand.Execute(null);
        viewModel.ToggleFavoriteCommand.Execute(null);
        viewModel.DeleteCommand.Execute(null);

        Assert.Equal(new[] { "open", "copy", "edit", "category", "favorite", "delete" }, interaction.Calls);
    }

    [Fact]
    public void Commands_are_disabled_when_the_shell_does_not_handle_channels()
    {
        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"));

        Assert.False(viewModel.OpenCommand.CanExecute(null));
        Assert.False(viewModel.CopyUrlCommand.CanExecute(null));
        Assert.False(viewModel.EditCommand.CanExecute(null));
        Assert.False(viewModel.ChangeCategoryCommand.CanExecute(null));
        Assert.False(viewModel.ToggleFavoriteCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void Sample_channels_expose_no_mutating_actions()
    {
        var channel = TestData.CreateChannel("Sample");
        channel.IsSample = true;

        var viewModel = new ChannelViewModel(channel, new RecordingInteraction());

        Assert.True(viewModel.IsSample);
        Assert.False(viewModel.CanModify);
        Assert.False(viewModel.OpenCommand.CanExecute(null));
        Assert.False(viewModel.CopyUrlCommand.CanExecute(null));
        Assert.False(viewModel.EditCommand.CanExecute(null));
        Assert.False(viewModel.ChangeCategoryCommand.CanExecute(null));
        Assert.False(viewModel.ToggleFavoriteCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void The_cached_avatar_is_resolved_through_the_image_provider()
    {
        var channel = TestData.CreateChannel("Alpha");
        channel.ThumbnailPath = "avatars/0123456789abcdef0123456789abcdef.png";
        var avatars = new StubAvatarProvider();

        var viewModel = new ChannelViewModel(channel, avatars: avatars);

        // Constructing a view model is cheap: the image is only resolved when it is displayed.
        Assert.Null(avatars.RequestedPath);
        Assert.False(viewModel.HasAvatar);
        Assert.Equal("avatars/0123456789abcdef0123456789abcdef.png", avatars.RequestedPath);
    }

    [Fact]
    public void A_channel_without_an_avatar_uses_the_letter_placeholder()
    {
        var avatars = new StubAvatarProvider();

        var viewModel = new ChannelViewModel(TestData.CreateChannel("Alpha"), avatars: avatars);

        Assert.Null(avatars.RequestedPath);
        Assert.False(viewModel.HasAvatar);
        Assert.Equal("A", viewModel.Initial);
    }
}
