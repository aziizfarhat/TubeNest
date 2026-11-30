using TubeNest.Models;
using TubeNest.Services.Categories;
using TubeNest.Services.Channels;
using TubeNest.ViewModels;

#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Covers the add-dialog lookup/preview flow. A lookup is an optional convenience: every failure
/// must leave the manual add path working, and a preview must never leak into a save for a
/// different URL.
/// </summary>
public class ChannelEditorYouTubeTests
{
    private static ChannelMetadata Metadata() => new()
    {
        ChannelId = "UCabcdefghijklmnopqrstuv",
        Name = "API Name",
        Handle = "@apihandle",
        Description = "API description",
        AvatarUrl = "https://yt3.ggpht.com/a/avatar.png",
        CanonicalUrl = "https://www.youtube.com/@apihandle",
        RetrievedAt = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero),
    };

    private static ChannelEditorViewModel Create(
        FakeYouTubeService? youtube = null,
        Func<ChannelDraft, ChannelMetadata?, Task<ChannelSaveResult>>? save = null,
        Channel? existing = null)
    {
        return new ChannelEditorViewModel(
            TestData.CreateLocalization(),
            BuiltInCategories.Create(),
            existing,
            save ?? ((_, _) => Task.FromResult(ChannelSaveResult.Fail(ChannelValidationError.None))),
            avatars: null,
            youtube: youtube);
    }

    [Fact]
    public void Lookup_is_offered_only_while_adding_with_a_configured_key()
    {
        Assert.True(Create(youtube: new FakeYouTubeService()).IsLookupAvailable);

        Assert.False(Create(youtube: new FakeYouTubeService(isConfigured: false)).IsLookupAvailable);
        Assert.False(Create(youtube: null).IsLookupAvailable);

        var editing = Create(youtube: new FakeYouTubeService(), existing: TestData.CreateChannel("Existing"));
        Assert.False(editing.IsLookupAvailable);
    }

    [Fact]
    public async Task A_successful_lookup_shows_a_preview_and_fills_empty_fields()
    {
        var youtube = new FakeYouTubeService(_ => Metadata());
        var viewModel = Create(youtube);
        viewModel.Url = "https://www.youtube.com/@apihandle";

        await viewModel.LookupCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasPreview);
        Assert.False(viewModel.HasLookupError);
        Assert.Equal("API Name", viewModel.PreviewName);
        Assert.Equal("@apihandle", viewModel.PreviewHandle);
        Assert.Equal("API description", viewModel.PreviewDescription);
        Assert.Equal("https://www.youtube.com/@apihandle", viewModel.PreviewUrl);
        Assert.Equal("API Name", viewModel.Name);
        Assert.Equal("@apihandle", viewModel.Handle);
        Assert.Equal("API description", viewModel.Description);
        Assert.Equal(viewModel.Url, youtube.LastUrl);
    }

    [Fact]
    public async Task A_lookup_never_overwrites_values_the_user_typed()
    {
        var viewModel = Create(new FakeYouTubeService(_ => Metadata()));
        viewModel.Url = "https://www.youtube.com/@apihandle";
        viewModel.Name = "My Name";
        viewModel.Handle = "@mine";
        viewModel.Description = "My description";

        await viewModel.LookupCommand.ExecuteAsync(null);

        Assert.Equal("My Name", viewModel.Name);
        Assert.Equal("@mine", viewModel.Handle);
        Assert.Equal("My description", viewModel.Description);
        Assert.Equal("API Name", viewModel.PreviewName);
    }

    [Fact]
    public async Task A_failed_lookup_is_localized_and_leaves_manual_add_working()
    {
        var channel = TestData.CreateChannel("Manual");
        ChannelMetadata? receivedMetadata = null;
        ChannelDraft? receivedDraft = null;
        var viewModel = Create(
            new FakeYouTubeService(_ => throw new YouTubeApiException(
                YouTubeApiFailure.ChannelNotFound,
                "generic")),
            (draft, metadata) =>
            {
                receivedDraft = draft;
                receivedMetadata = metadata;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        viewModel.Url = "https://www.youtube.com/@missing";
        await viewModel.LookupCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasLookupError);
        Assert.False(viewModel.HasPreview);
        Assert.Contains("no channel", viewModel.LookupError, StringComparison.OrdinalIgnoreCase);

        viewModel.Name = "Manual";
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(receivedDraft);
        Assert.Equal("Manual", receivedDraft!.Name);
        Assert.Null(receivedMetadata);
    }

    [Fact]
    public async Task Saving_after_a_lookup_passes_the_metadata_to_the_manager()
    {
        var metadata = Metadata();
        var channel = TestData.CreateChannel("API Name");
        ChannelMetadata? received = null;
        var viewModel = Create(
            new FakeYouTubeService(_ => metadata),
            (_, value) =>
            {
                received = value;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        viewModel.Url = "https://www.youtube.com/@apihandle";
        await viewModel.LookupCommand.ExecuteAsync(null);
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Same(metadata, received);
    }

    [Fact]
    public async Task Editing_the_url_after_a_lookup_discards_the_preview()
    {
        var channel = TestData.CreateChannel("Manual");
        ChannelMetadata? received = Metadata();
        var viewModel = Create(
            new FakeYouTubeService(_ => Metadata()),
            (_, value) =>
            {
                received = value;
                return Task.FromResult(ChannelSaveResult.Success(channel));
            });

        viewModel.Url = "https://www.youtube.com/@apihandle";
        await viewModel.LookupCommand.ExecuteAsync(null);
        Assert.True(viewModel.HasPreview);

        viewModel.Url = "https://www.youtube.com/@different";
        Assert.False(viewModel.HasPreview);

        await viewModel.SaveCommand.ExecuteAsync(null);
        Assert.Null(received);
    }

    [Fact]
    public void The_quota_warning_appears_only_for_c_links()
    {
        var viewModel = Create(new FakeYouTubeService());

        viewModel.Url = "https://www.youtube.com/c/LegacyName";
        Assert.True(viewModel.HasQuotaWarning);

        viewModel.Url = "https://www.youtube.com/@handle";
        Assert.False(viewModel.HasQuotaWarning);
    }

    [Fact]
    public async Task A_metadata_failure_on_save_is_shown_inline()
    {
        var viewModel = Create(
            save: (_, _) => Task.FromResult(ChannelSaveResult.FailMetadata(YouTubeApiFailure.QuotaExceeded)));

        viewModel.Name = "Manual";
        viewModel.Url = "https://www.youtube.com/@manual";

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Contains("quota", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChannelEditorField.Url, viewModel.ErrorField);
    }
}
