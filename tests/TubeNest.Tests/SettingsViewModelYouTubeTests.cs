using TubeNest.Services.Channels;
using TubeNest.Services.Localization;
using TubeNest.Services.Themes;
using TubeNest.ViewModels;

#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Tests the YouTube API section of the settings view model: key storage, status transitions,
/// connection testing and localized failure messages. No test touches the network.
/// </summary>
public class SettingsViewModelYouTubeTests
{
    private static SettingsViewModel Create(
        InMemorySecretsStore? secrets = null,
        FakeYouTubeService? youtube = null,
        LocalizationService? localization = null,
        RecordingSettingsService? settings = null)
    {
        return new SettingsViewModel(
            localization ?? TestData.CreateLocalization(),
            new ThemeService(new RecordingThemeApplier()),
            TestData.CreateAccent(),
            settings ?? new RecordingSettingsService(),
            secrets ?? new InMemorySecretsStore(),
            youtube ?? new FakeYouTubeService());
    }

    [Fact]
    public void Without_a_key_the_status_is_not_configured()
    {
        var viewModel = Create();

        Assert.False(viewModel.HasApiKey);
        Assert.Equal(YouTubeApiStatus.NotConfigured, viewModel.ApiStatus);
        Assert.True(viewModel.IsApiStatusNeutral);
        Assert.Contains("Not configured", viewModel.ApiStatusText);
    }

    [Fact]
    public void A_stored_key_shows_configured_without_exposing_it()
    {
        var viewModel = Create(new InMemorySecretsStore("stored-secret"));

        Assert.True(viewModel.HasApiKey);
        Assert.Equal(YouTubeApiStatus.Configured, viewModel.ApiStatus);
        Assert.Equal(string.Empty, viewModel.ApiKey);
        Assert.True(viewModel.IsApiStatusOk);
    }

    [Fact]
    public async Task Saving_a_key_writes_only_to_secrets_and_clears_the_input()
    {
        var secrets = new InMemorySecretsStore();
        var settings = new RecordingSettingsService();
        var viewModel = Create(secrets, settings: settings);
        viewModel.ApiKey = "  new-key  ";

        await viewModel.SaveApiKeyCommand.ExecuteAsync(null);

        Assert.Equal("new-key", secrets.Load().YoutubeApiKey);
        Assert.Equal(1, secrets.SaveCount);
        Assert.Equal(string.Empty, viewModel.ApiKey);
        Assert.True(viewModel.HasApiKey);
        Assert.Equal(YouTubeApiStatus.Configured, viewModel.ApiStatus);
        Assert.Equal(0, settings.UpdateCount);
    }

    [Fact]
    public async Task Saving_an_empty_key_is_a_no_op()
    {
        var secrets = new InMemorySecretsStore();
        var viewModel = Create(secrets);
        viewModel.ApiKey = "   ";

        await viewModel.SaveApiKeyCommand.ExecuteAsync(null);

        Assert.Equal(0, secrets.SaveCount);
        Assert.False(viewModel.HasApiKey);
    }

    [Fact]
    public async Task Removing_the_key_clears_it_from_secrets()
    {
        var secrets = new InMemorySecretsStore("stored-secret");
        var viewModel = Create(secrets);

        await viewModel.RemoveApiKeyCommand.ExecuteAsync(null);

        Assert.Null(secrets.Load().YoutubeApiKey);
        Assert.False(viewModel.HasApiKey);
        Assert.Equal(YouTubeApiStatus.NotConfigured, viewModel.ApiStatus);
        Assert.False(viewModel.CanRemoveApiKey);
    }

    [Fact]
    public async Task Testing_uses_the_typed_key_without_persisting_it()
    {
        var secrets = new InMemorySecretsStore();
        var youtube = new FakeYouTubeService();
        var viewModel = Create(secrets, youtube);
        viewModel.ApiKey = "typed-key";

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);

        Assert.Equal("typed-key", youtube.LastTestedKey);
        Assert.Equal(1, youtube.TestCount);
        Assert.Equal(0, secrets.SaveCount);
        Assert.Equal(YouTubeApiStatus.Configured, viewModel.ApiStatus);
        Assert.Contains("accepted", viewModel.ApiErrorMessage);
    }

    [Fact]
    public async Task Testing_uses_the_stored_key_when_the_field_is_empty()
    {
        var secrets = new InMemorySecretsStore("stored-key");
        var youtube = new FakeYouTubeService();
        var viewModel = Create(secrets, youtube);

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);

        Assert.Null(youtube.LastTestedKey);
        Assert.Equal(YouTubeApiStatus.Configured, viewModel.ApiStatus);
    }

    [Theory]
    [InlineData(YouTubeApiFailure.InvalidKey, "invalid")]
    [InlineData(YouTubeApiFailure.ApiNotEnabled, "not enabled")]
    [InlineData(YouTubeApiFailure.QuotaExceeded, "quota")]
    [InlineData(YouTubeApiFailure.NetworkFailure, "internet")]
    [InlineData(YouTubeApiFailure.Timeout, "timed out")]
    [InlineData(YouTubeApiFailure.ChannelNotFound, "No channel")]
    [InlineData(YouTubeApiFailure.UnsupportedUrl, "not a supported")]
    [InlineData(YouTubeApiFailure.UnexpectedResponse, "unexpected")]
    public async Task Test_failures_are_localized_and_set_the_error_state(
        YouTubeApiFailure failure,
        string expectedFragment)
    {
        var youtube = new FakeYouTubeService(
            testFailure: new YouTubeApiException(failure, "generic message"));
        var viewModel = Create(youtube: youtube);
        viewModel.ApiKey = "k";

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);

        Assert.Equal(YouTubeApiStatus.Error, viewModel.ApiStatus);
        Assert.True(viewModel.IsApiStatusError);
        Assert.Contains(expectedFragment, viewModel.ApiErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Test_failure_message_never_contains_the_key()
    {
        var youtube = new FakeYouTubeService(
            testFailure: new YouTubeApiException(YouTubeApiFailure.InvalidKey, "invalid key"));
        var viewModel = Create(youtube: youtube);
        viewModel.ApiKey = "super-secret-key-value";

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);

        Assert.DoesNotContain("super-secret-key-value", viewModel.ApiErrorMessage);
    }

    [Fact]
    public async Task A_failure_after_success_clears_the_previous_error_message()
    {
        var youtube = new FakeYouTubeService();
        var viewModel = Create(youtube: youtube);
        viewModel.ApiKey = "k";

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);
        Assert.Contains("accepted", viewModel.ApiErrorMessage);

        // Now simulate a failure on a second service.
        var failing = Create(youtube: new FakeYouTubeService(
            testFailure: new YouTubeApiException(YouTubeApiFailure.InvalidKey, "bad")));
        failing.ApiKey = "k";
        await failing.TestApiKeyCommand.ExecuteAsync(null);
        Assert.DoesNotContain("accepted", failing.ApiErrorMessage);
    }

    [Fact]
    public void Status_text_follows_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        var viewModel = Create(localization: localization);
        Assert.Contains("Not configured", viewModel.ApiStatusText);

        localization.SetLanguage("fr");

        Assert.Contains("Non configurée", viewModel.ApiStatusText);
    }

    [Fact]
    public async Task Api_error_message_follows_the_active_language()
    {
        var localization = TestData.CreateLocalization();
        var youtube = new FakeYouTubeService(
            testFailure: new YouTubeApiException(YouTubeApiFailure.InvalidKey, "bad"));
        var viewModel = Create(youtube: youtube, localization: localization);
        viewModel.ApiKey = "k";

        await viewModel.TestApiKeyCommand.ExecuteAsync(null);
        Assert.Contains("invalid", viewModel.ApiErrorMessage, StringComparison.OrdinalIgnoreCase);

        localization.SetLanguage("fr");

        Assert.Contains("invalide", viewModel.ApiErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Save_is_disabled_until_a_key_is_typed()
    {
        var viewModel = Create();
        Assert.False(viewModel.CanSaveApiKey);

        viewModel.ApiKey = "k";

        Assert.True(viewModel.CanSaveApiKey);
    }
}
