using Avalonia.Media.Imaging;
using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.ViewModels;

namespace TubeNest.Tests;

/// <summary>
/// Drives the three channel dialogs through their view models. Validation, persistence and
/// duplicate detection belong to <see cref="ChannelManager"/> and are covered there; these tests
/// prove the dialogs prefill, forward the draft and map failures to localized messages.
/// </summary>
public class ChannelDialogViewModelTests
{
    private sealed class StubAvatarProvider : IAvatarImageProvider
    {
        public Bitmap? Result { get; set; }

        public string? RequestedPath { get; private set; }

        public Bitmap? Get(string? relativePath)
        {
            RequestedPath = relativePath;
            return Result;
        }
    }

    private static LocalizationService Localization() => TestData.CreateLocalization();

    private static ChannelCategoryOption CategoryOption(LocalizationService localization, string? id) =>
        new(id, id is null
            ? localization.Get("Nav.Uncategorized")
            : BuiltInCategories.Create().Single(category => category.Id == id)
                .GetDisplayName(localization.CurrentLanguage));

    private static List<ChannelCategoryOption> Options(LocalizationService localization) =>
        new[]
        {
            CategoryOption(localization, null),
            CategoryOption(localization, BuiltInCategories.ScienceId),
        }.ToList();

    [Fact]
    public void A_new_editor_starts_empty_on_uncategorized()
    {
        var localization = Localization();

        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.False(viewModel.IsEditing);
        Assert.Equal("Add channel", viewModel.Title);
        Assert.Equal("Add channel", viewModel.SaveLabel);
        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Equal(string.Empty, viewModel.Url);
        Assert.Equal(string.Empty, viewModel.Handle);
        Assert.Equal(string.Empty, viewModel.Description);
        Assert.Equal(string.Empty, viewModel.Notes);
        Assert.False(viewModel.HasAvatar);
        Assert.Null(viewModel.AvatarPreview);
        Assert.Null(viewModel.AvatarSourcePath);
        Assert.False(viewModel.HasError);
        Assert.Equal("Uncategorized", viewModel.Categories[^1].Name);
        Assert.Null(viewModel.Categories[^1].Id);
        Assert.Same(viewModel.Categories[^1], viewModel.SelectedCategory);
    }

    [Fact]
    public void Editor_field_directions_follow_the_text_and_notify()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.NameFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.UrlFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.HandleFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.DescriptionFlowDirection);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        viewModel.Name = "قرية الجدة";
        viewModel.Handle = "@قريةالجدة";
        viewModel.Description = "قناة عربية";
        viewModel.Url = "https://www.youtube.com/@AstroFécond";

        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.NameFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.HandleFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.DescriptionFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.UrlFlowDirection);
        Assert.Contains(nameof(ChannelEditorViewModel.NameFlowDirection), changed);
        Assert.Contains(nameof(ChannelEditorViewModel.HandleFlowDirection), changed);
        Assert.Contains(nameof(ChannelEditorViewModel.DescriptionFlowDirection), changed);
    }

    [Fact]
    public void Preview_directions_follow_the_preview_text()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        viewModel.PreviewName = "قناة";
        viewModel.PreviewHandle = "@قناة";
        viewModel.PreviewDescription = "وصف";
        viewModel.PreviewUrl = "https://www.youtube.com/@قناة";

        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.PreviewNameFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.PreviewHandleFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, viewModel.PreviewDescriptionFlowDirection);
        Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, viewModel.PreviewUrlFlowDirection);
    }

    [Fact]
    public void Editor_category_options_carry_icons_and_the_folder_for_uncategorized()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.Equal(
            "flask",
            viewModel.Categories.Single(option => option.Id == BuiltInCategories.ScienceId).IconKey);
        Assert.True(viewModel.Categories[^1].IsUncategorized);
        Assert.Equal(CategoryIcons.UncategorizedKey, viewModel.Categories[^1].IconKey);
        Assert.True(viewModel.Categories[^1].HasIcon);
    }

    [Fact]
    public void An_existing_channel_prefills_every_editable_field_and_its_category()
    {
        var localization = Localization();
        var channel = TestData.CreateChannel("Deep Field", BuiltInCategories.ScienceId, handle: "@deep");
        channel.Url = "https://www.youtube.com/@deep";
        channel.Description = "Space";
        channel.CustomNotes = "Watch the lenses";
        channel.ThumbnailPath = "avatars/0123456789abcdef0123456789abcdef.png";
        var avatars = new StubAvatarProvider();

        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            channel,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(channel)),
            avatars);

        Assert.True(viewModel.IsEditing);
        Assert.Equal("Edit channel", viewModel.Title);
        Assert.Equal("Save", viewModel.SaveLabel);
        Assert.Equal("Deep Field", viewModel.Name);
        Assert.Equal("https://www.youtube.com/@deep", viewModel.Url);
        Assert.Equal("@deep", viewModel.Handle);
        Assert.Equal("Space", viewModel.Description);
        Assert.Equal("Watch the lenses", viewModel.Notes);
        Assert.Equal(BuiltInCategories.ScienceId, viewModel.SelectedCategory!.Id);
        Assert.True(viewModel.HasAvatar);
        Assert.Equal("avatars/0123456789abcdef0123456789abcdef.png", avatars.RequestedPath);
    }

    [Fact]
    public async Task Saving_forwards_the_draft_and_closes_with_success()
    {
        var localization = Localization();
        ChannelDraft? received = null;
        var channel = TestData.CreateChannel("Deep Field", BuiltInCategories.ScienceId);
        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            existing: null,
            (draft, _) =>
            {
                received = draft;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        viewModel.Name = "  Deep Field  ";
        viewModel.Url = "youtube.com/@deepfield";
        viewModel.Handle = "@deepfield";
        viewModel.Description = " Space ";
        viewModel.Notes = " Watch the lenses ";
        viewModel.SelectedCategory = viewModel.Categories.Single(option => option.Id == BuiltInCategories.ScienceId);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(received);
        Assert.Equal("  Deep Field  ", received!.Name);
        Assert.Equal("youtube.com/@deepfield", received.Url);
        Assert.Equal("@deepfield", received.Handle);
        Assert.Equal(" Space ", received.Description);
        Assert.Equal(" Watch the lenses ", received.Notes);
        Assert.Equal(BuiltInCategories.ScienceId, received.CategoryId);
        Assert.False(received.RemoveAvatar);
        Assert.Equal(new[] { true }, closed);
        Assert.False(viewModel.HasError);
        Assert.False(viewModel.IsSaving);
    }

    [Theory]
    [InlineData(ChannelValidationError.NameRequired, "Enter a channel name.")]
    [InlineData(ChannelValidationError.UrlRequired, "Enter a YouTube channel URL.")]
    [InlineData(ChannelValidationError.UrlNotYouTube, "This is not a YouTube URL.")]
    [InlineData(ChannelValidationError.UrlUnsupportedScheme, "Only http and https addresses can be added.")]
    [InlineData(ChannelValidationError.UrlMalformed, "This URL is not valid.")]
    [InlineData(ChannelValidationError.UrlShortLink, "A youtu.be link is a video link. Paste the channel page URL instead.")]
    [InlineData(ChannelValidationError.UrlVideo, "This is a video link. Paste the channel page URL instead.")]
    [InlineData(ChannelValidationError.UrlPlaylist, "This is a playlist link. Paste the channel page URL instead.")]
    [InlineData(ChannelValidationError.UrlUnsupported, "This YouTube link is not a channel address.")]
    [InlineData(ChannelValidationError.UrlInvalidHandle, "The handle in this URL is not valid.")]
    [InlineData(ChannelValidationError.UrlInvalidChannelId, "The channel ID in this URL is not valid.")]
    [InlineData(ChannelValidationError.UrlInvalidUserName, "The name in this URL is not valid.")]
    [InlineData(ChannelValidationError.Duplicate, "This channel is already in your library.")]
    [InlineData(ChannelValidationError.CategoryNotFound, "This category no longer exists.")]
    [InlineData(ChannelValidationError.InvalidHandle, "Use letters, digits, dots, hyphens and underscores for the handle.")]
    [InlineData(ChannelValidationError.AvatarMissing, "The selected image could not be found.")]
    [InlineData(ChannelValidationError.AvatarNotAnImage, "Choose a PNG, JPEG, GIF, BMP or WebP image.")]
    [InlineData(ChannelValidationError.AvatarTooLarge, "The image must be 5 MB or smaller.")]
    [InlineData(ChannelValidationError.AvatarCopyFailed, "The image could not be copied.")]
    [InlineData(ChannelValidationError.SampleLocked, "Sample channels cannot be changed.")]
    [InlineData(ChannelValidationError.NotFound, "This channel no longer exists.")]
    public async Task A_rejected_save_shows_the_localized_reason_and_stays_open(
        ChannelValidationError error,
        string expected)
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(error)));

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Equal(expected, viewModel.ErrorMessage);
        Assert.Empty(closed);
        Assert.False(viewModel.IsSaving);
    }

    [Fact]
    public async Task An_overlong_name_error_includes_the_configured_limit()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.NameTooLong)));

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Equal(
            $"A channel name must be {ChannelManager.MaxNameLength} characters or fewer.",
            viewModel.ErrorMessage);
    }

    [Fact]
    public async Task A_duplicate_save_names_the_existing_channel_next_to_the_url_field()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(
                ChannelSaveResult.Fail(ChannelValidationError.Duplicate, "Deep Field")));

        ChannelEditorField? reportedField = null;
        viewModel.ValidationFailed += (_, field) => reportedField = field;

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.True(viewModel.HasUrlError);
        Assert.Equal(ChannelEditorField.Url, viewModel.ErrorField);
        Assert.Equal("This channel already exists: \"Deep Field\".", viewModel.ErrorMessage);
        Assert.Equal(viewModel.ErrorMessage, viewModel.UrlError);
        Assert.Equal(ChannelEditorField.Url, reportedField);
    }

    [Fact]
    public async Task Editing_the_url_clears_the_duplicate_banner_and_inline_error()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(
                ChannelSaveResult.Fail(ChannelValidationError.Duplicate, "Deep Field")));

        await viewModel.SaveCommand.ExecuteAsync(null);
        Assert.True(viewModel.HasError);

        viewModel.Url = "https://www.youtube.com/@deepfield";

        Assert.False(viewModel.HasError);
        Assert.False(viewModel.HasUrlError);
        Assert.Equal(string.Empty, viewModel.ErrorMessage);
        Assert.Equal(string.Empty, viewModel.UrlError);
        Assert.Equal(ChannelEditorField.None, viewModel.ErrorField);
    }

    [Fact]
    public async Task Editing_another_field_keeps_the_url_error_visible()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(
                ChannelSaveResult.Fail(ChannelValidationError.Duplicate, "Deep Field")));

        await viewModel.SaveCommand.ExecuteAsync(null);

        viewModel.Name = "A different name";

        Assert.True(viewModel.HasError);
        Assert.True(viewModel.HasUrlError);
        Assert.Equal(ChannelEditorField.Url, viewModel.ErrorField);
    }

    [Theory]
    [InlineData(ChannelValidationError.NameRequired, ChannelEditorField.Name)]
    [InlineData(ChannelValidationError.NameTooLong, ChannelEditorField.Name)]
    [InlineData(ChannelValidationError.UrlRequired, ChannelEditorField.Url)]
    [InlineData(ChannelValidationError.UrlUnsupported, ChannelEditorField.Url)]
    [InlineData(ChannelValidationError.Duplicate, ChannelEditorField.Url)]
    [InlineData(ChannelValidationError.InvalidHandle, ChannelEditorField.Handle)]
    [InlineData(ChannelValidationError.CategoryNotFound, ChannelEditorField.Category)]
    [InlineData(ChannelValidationError.AvatarTooLarge, ChannelEditorField.Avatar)]
    [InlineData(ChannelValidationError.SampleLocked, ChannelEditorField.None)]
    public async Task A_rejected_save_targets_the_relevant_field(
        ChannelValidationError error,
        ChannelEditorField expected)
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(error)));

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Equal(expected, viewModel.ErrorField);
    }

    [Fact]
    public void Removing_the_avatar_clears_it_and_marks_the_removal()
    {
        var localization = Localization();
        var channel = TestData.CreateChannel("Deep Field");
        channel.ThumbnailPath = "avatars/0123456789abcdef0123456789abcdef.png";
        var avatars = new StubAvatarProvider { Result = null };

        var viewModel = new ChannelEditorViewModel(
            localization,
            BuiltInCategories.Create(),
            channel,
            (_, _) => Task.FromResult(ChannelSaveResult.Success(channel)),
            avatars);

        viewModel.RemoveAvatarCommand.Execute(null);

        Assert.False(viewModel.HasAvatar);
        Assert.Null(viewModel.AvatarPreview);
        Assert.Null(viewModel.AvatarSourcePath);
    }

    [Fact]
    public async Task A_removed_avatar_is_reported_to_the_save_callback()
    {
        var channel = TestData.CreateChannel("Deep Field");
        channel.ThumbnailPath = "avatars/0123456789abcdef0123456789abcdef.png";
        ChannelDraft? received = null;
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            channel,
            (draft, _) =>
            {
                received = draft;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        viewModel.RemoveAvatarCommand.Execute(null);
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(received);
        Assert.True(received!.RemoveAvatar);
        Assert.Null(received.AvatarSourcePath);
    }

    [Fact]
    public void Choosing_a_non_image_file_is_reported_and_keeps_the_current_avatar()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("not-an-image.png");
        File.WriteAllText(path, "definitely not a PNG");

        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        var accepted = viewModel.SetAvatarSource(path);

        Assert.False(accepted);
        Assert.True(viewModel.HasError);
        Assert.Equal("Choose a PNG, JPEG, GIF, BMP or WebP image.", viewModel.ErrorMessage);
        Assert.False(viewModel.HasAvatar);
        Assert.Null(viewModel.AvatarSourcePath);
    }

    [Fact]
    public void Choosing_an_empty_path_is_ignored()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.False(viewModel.SetAvatarSource(null));
        Assert.False(viewModel.SetAvatarSource("   "));
        Assert.False(viewModel.HasError);
    }

    [Fact]
    public void The_pick_command_asks_the_view_to_open_the_file_picker()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        var raised = 0;
        viewModel.PickAvatarRequested += (_, _) => raised++;

        viewModel.PickAvatarCommand.Execute(null);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Cancelling_closes_without_saving()
    {
        var viewModel = new ChannelEditorViewModel(
            Localization(),
            BuiltInCategories.Create(),
            existing: null,
            (_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        viewModel.CancelCommand.Execute(null);

        Assert.Equal(new[] { false }, closed);
    }

    [Fact]
    public void The_delete_dialog_names_the_channel_and_formats_its_title()
    {
        var channel = TestData.CreateChannel("Deep Field");
        var viewModel = new ChannelDeleteViewModel(
            Localization(),
            channel,
            () => Task.FromResult(ChannelSaveResult.Success(channel)));

        Assert.Equal("Deep Field", viewModel.ChannelName);
        Assert.Equal(channel.Url, viewModel.Url);
        Assert.Equal("Delete \"Deep Field\"?", viewModel.Title);
        Assert.Equal("Delete channel", viewModel.ConfirmLabel);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.Warning));
    }

    [Fact]
    public async Task Confirming_deletion_calls_the_callback_and_closes()
    {
        var channel = TestData.CreateChannel("Deep Field");
        var calls = 0;
        var viewModel = new ChannelDeleteViewModel(
            Localization(),
            channel,
            () =>
            {
                calls++;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, deleted) => closed.Add(deleted);

        await viewModel.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(1, calls);
        Assert.Equal(new[] { true }, closed);
        Assert.False(viewModel.IsDeleting);
        Assert.False(viewModel.HasError);
    }

    [Theory]
    [InlineData(ChannelValidationError.NotFound, "This channel no longer exists.")]
    [InlineData(ChannelValidationError.SampleLocked, "Sample channels cannot be changed.")]
    [InlineData(ChannelValidationError.None, "The change could not be saved.")]
    public async Task A_failed_deletion_keeps_the_dialog_open_with_a_message(
        ChannelValidationError error,
        string expected)
    {
        var channel = TestData.CreateChannel("Deep Field");
        var viewModel = new ChannelDeleteViewModel(
            Localization(),
            channel,
            () => Task.FromResult(ChannelSaveResult.Fail(error)));

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, deleted) => closed.Add(deleted);

        await viewModel.DeleteCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Equal(expected, viewModel.ErrorMessage);
        Assert.Empty(closed);
    }

    [Fact]
    public void Cancelling_deletion_closes_without_calling_the_callback()
    {
        var channel = TestData.CreateChannel("Deep Field");
        var calls = 0;
        var viewModel = new ChannelDeleteViewModel(
            Localization(),
            channel,
            () =>
            {
                calls++;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, deleted) => closed.Add(deleted);

        viewModel.CancelCommand.Execute(null);

        Assert.Equal(0, calls);
        Assert.Equal(new[] { false }, closed);
    }

    [Fact]
    public void The_category_dialog_prefills_the_current_category()
    {
        var localization = Localization();
        var viewModel = new ChannelCategoryViewModel(
            localization,
            Options(localization),
            BuiltInCategories.ScienceId,
            "Deep Field",
            _ => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.Equal("Deep Field", viewModel.ChannelName);
        Assert.Equal("Change category", viewModel.Title);
        Assert.Equal("Save", viewModel.SaveLabel);
        Assert.Equal(BuiltInCategories.ScienceId, viewModel.SelectedCategory!.Id);
    }

    [Fact]
    public void The_category_dialog_falls_back_to_uncategorized_for_an_unknown_id()
    {
        var localization = Localization();
        var viewModel = new ChannelCategoryViewModel(
            localization,
            Options(localization),
            "custom-missing",
            "Deep Field",
            _ => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None)));

        Assert.Null(viewModel.SelectedCategory!.Id);
    }

    [Fact]
    public async Task Saving_the_category_forwards_the_selected_id()
    {
        var localization = Localization();
        string? received = "not-called";
        var viewModel = new ChannelCategoryViewModel(
            localization,
            Options(localization),
            currentCategoryId: null,
            "Deep Field",
            categoryId =>
            {
                received = categoryId;
                return Task.FromResult(ChannelSaveResult.Success(TestData.CreateChannel("Deep Field")));
            });

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        viewModel.SelectedCategory = viewModel.Categories.Single(option => option.Id == BuiltInCategories.ScienceId);
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal(BuiltInCategories.ScienceId, received);
        Assert.Equal(new[] { true }, closed);
        Assert.False(viewModel.IsSaving);
    }

    [Theory]
    [InlineData(ChannelValidationError.CategoryNotFound, "This category no longer exists.")]
    [InlineData(ChannelValidationError.SampleLocked, "Sample channels cannot be changed.")]
    [InlineData(ChannelValidationError.NotFound, "This channel no longer exists.")]
    [InlineData(ChannelValidationError.None, "The change could not be saved.")]
    public async Task A_failed_category_change_shows_the_reason_and_stays_open(
        ChannelValidationError error,
        string expected)
    {
        var localization = Localization();
        var viewModel = new ChannelCategoryViewModel(
            localization,
            Options(localization),
            currentCategoryId: null,
            "Deep Field",
            _ => Task.FromResult(ChannelSaveResult.Fail(error)));

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Equal(expected, viewModel.ErrorMessage);
        Assert.Empty(closed);
    }

    [Fact]
    public void Cancelling_the_category_dialog_closes_without_saving()
    {
        var localization = Localization();
        var calls = 0;
        var viewModel = new ChannelCategoryViewModel(
            localization,
            Options(localization),
            currentCategoryId: null,
            "Deep Field",
            _ =>
            {
                calls++;
                return Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None));
            });

        var closed = new List<bool>();
        viewModel.CloseRequested += (_, saved) => closed.Add(saved);

        viewModel.CancelCommand.Execute(null);

        Assert.Equal(0, calls);
        Assert.Equal(new[] { false }, closed);
    }
}
