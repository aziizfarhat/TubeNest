using System.Net;
using System.Net.Http;
using System.Text.Json;
using TubeNest.Models;
using TubeNest.Persistence;
using TubeNest.Services.Channels;

// The tests below use in-memory stubs and tiny fixed timeouts; they never perform real I/O
// that would benefit from xUnit's per-test cancellation token, and the timeout test must own
// its cancellation source.
#pragma warning disable xUnit1051

namespace TubeNest.Tests;

/// <summary>
/// Tests the YouTube Data API integration layer: resolution strategy, error classification,
/// response parsing and the service itself. All HTTP is mocked with a stub handler; no test
/// uses a real API key or touches the network.
/// </summary>
public class YouTubeServiceTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond ?? throw new ArgumentNullException(nameof(respond));
        }

        public List<HttpRequestMessage> Sent { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Sent.Add(request);
            return Task.FromResult(_respond(request));
        }
    }

    private static StubHandler Respond(HttpResponseMessage response) =>
        new(_ => response);

    private static StubHandler Respond(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
        new(responder);

    private static ISecretsStore TempSecrets(string key)
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var store = new SecretsStore(Path.Combine(dir, "secrets.json"));
        store.SaveAsync(WithKey(key)).GetAwaiter().GetResult();
        return store;
    }

    private static IYouTubeService CreateService(StubHandler handler, ISecretsStore? secrets = null)
    {
        var client = new HttpClient(handler) { BaseAddress = YouTubeService.ApiBaseUri };
        return new YouTubeService(() => client, secrets ?? TempSecrets("test-key"), TimeSpan.FromMilliseconds(500));
    }

    private static AppSecrets WithKey(string key) => new() { YoutubeApiKey = key };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string ChannelsListResponse(string channelId, string title, string? handle = null, string? avatar = null)
    {
        var snippet = new Dictionary<string, object?>
        {
            ["title"] = title,
            ["description"] = "A test channel.",
            ["thumbnails"] = new Dictionary<string, object?>
            {
                ["high"] = new Dictionary<string, object?>
                {
                    ["url"] = avatar ?? "https://yt3.ggpht.com/a/photo.jpg",
                },
            },
        };

        if (handle is not null)
        {
            snippet["customUrl"] = handle;
        }

        var payload = new Dictionary<string, object?>
        {
            ["kind"] = "youtube#channelListResponse",
            ["items"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["id"] = channelId,
                    ["snippet"] = snippet,
                },
            },
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string body) =>
        new(status)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        };

    // ── Strategy ──────────────────────────────────────────────────────────────

    [Fact]
    public void Strategy_uses_channels_by_id_for_channel_id_urls()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.ChannelId,
            "https://www.youtube.com/channel/UC123",
            "https://www.youtube.com/channel/uc123",
            "UC123",
            null);

        var query = YouTubeResolutionStrategy.BuildQuery(reference)!;

        Assert.True(query.ChannelId == "UC123");
        Assert.False(query.UsesSearch);
    }

    [Fact]
    public void Strategy_uses_forHandle_for_handle_urls()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.Handle,
            "https://www.youtube.com/@DeepField",
            "https://www.youtube.com/@deepfield",
            null,
            "@DeepField");

        var query = YouTubeResolutionStrategy.BuildQuery(reference)!;

        Assert.True(query.ForHandle == "DeepField");
        Assert.False(query.UsesSearch);
    }

    [Fact]
    public void Strategy_uses_forUsername_for_user_urls()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.User,
            "https://www.youtube.com/user/OldName",
            "https://www.youtube.com/user/oldname",
            null,
            null);

        var query = YouTubeResolutionStrategy.BuildQuery(reference)!;

        Assert.True(query.ForUsername == "OldName");
        Assert.False(query.UsesSearch);
    }

    [Fact]
    public void Strategy_tries_forHandle_then_forUsername_then_search_for_custom_names()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.CustomName,
            "https://www.youtube.com/c/CustomName",
            "https://www.youtube.com/c/customname",
            null,
            null);

        var queries = YouTubeResolutionStrategy.BuildQueries(reference);

        Assert.Equal(3, queries.Count);
        Assert.Equal("CustomName", queries[0].ForHandle);
        Assert.Equal("CustomName", queries[1].ForUsername);
        Assert.True(queries[2].UsesSearch);
        Assert.Equal("CustomName", queries[2].SearchQuery);
    }

    [Fact]
    public void Strategy_keeps_handle_urls_to_a_single_cheap_lookup()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.Handle,
            "https://www.youtube.com/@AstroFécond",
            "https://www.youtube.com/@astrofécond",
            null,
            "@AstroFécond");

        var queries = YouTubeResolutionStrategy.BuildQueries(reference);

        Assert.Single(queries);
        Assert.Equal("AstroFécond", queries[0].ForHandle);
        Assert.False(queries[0].UsesSearch);
    }

    [Fact]
    public void Strategy_tries_forUsername_then_search_for_user_urls()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.User,
            "https://www.youtube.com/user/OldName",
            "https://www.youtube.com/user/oldname",
            null,
            null);

        var queries = YouTubeResolutionStrategy.BuildQueries(reference);

        Assert.Equal(2, queries.Count);
        Assert.Equal("OldName", queries[0].ForUsername);
        Assert.True(queries[1].UsesSearch);
    }

    [Fact]
    public void Strategy_returns_null_when_no_lookup_name_exists()
    {
        var reference = new YouTubeChannelReference(
            YouTubeReferenceKind.CustomName,
            "https://www.youtube.com/c/",
            "https://www.youtube.com/c/",
            null,
            null);

        Assert.Null(YouTubeResolutionStrategy.BuildQuery(reference));
    }

    // ── Error classification ──────────────────────────────────────────────────

    [Theory]
    [InlineData("API_KEY_INVALID", YouTubeApiFailure.InvalidKey)]
    [InlineData("keyInvalid", YouTubeApiFailure.InvalidKey)]
    [InlineData("keyExpired", YouTubeApiFailure.InvalidKey)]
    public void Errors_classifies_invalid_key_details(string reason, YouTubeApiFailure expected)
    {
        var body = $"{{\"error\":{{\"errors\":[],\"details\":[{{\"reason\":\"{reason}\"}}]}}}}";
        Assert.Equal(expected, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_invalid_key_legacy()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"badRequest\"}],\"status\":\"INVALID_ARGUMENT\"}}";
        // badRequest alone without detail maps to UnexpectedResponse in 400; the key-specific
        // signals are API_KEY_INVALID / keyInvalid / keyExpired in details.
        Assert.Equal(YouTubeApiFailure.UnexpectedResponse, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_quota_exceeded()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"quotaExceeded\"}],\"details\":[{\"reason\":\"QUOTA_EXCEEDED\"}]}}";
        Assert.Equal(YouTubeApiFailure.QuotaExceeded, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_api_not_enabled_from_access_denied()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"forbidden\"}],\"details\":[{\"reason\":\"ACCESS_DENIED\"}]}}";
        Assert.Equal(YouTubeApiFailure.ApiNotEnabled, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_api_not_enabled_from_service_disabled()
    {
        var body = "{\"error\":{\"details\":[{\"reason\":\"SERVICE_DISABLED\"}]}}";
        Assert.Equal(YouTubeApiFailure.ApiNotEnabled, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_channel_not_found_on_404()
    {
        var body = "{\"error\":{\"message\":\"Not Found\",\"errors\":[{\"reason\":\"channelNotFound\"}]}}";
        Assert.Equal(YouTubeApiFailure.ChannelNotFound, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_unsupported_url_on_invalid_parameters()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"incompatibleParameters\"}],\"status\":\"BAD_REQUEST\"}}";
        Assert.Equal(YouTubeApiFailure.UnsupportedUrl, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body) }, body));
    }

    [Fact]
    public void Errors_classifies_malformed_body_safely()
    {
        var body = "not json";
        Assert.Equal(YouTubeApiFailure.UnexpectedResponse, YouTubeApiErrors.Classify(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(body) }, body));
    }

    // ── Response parsing ──────────────────────────────────────────────────────

    [Fact]
    public void Parser_parses_valid_channel_response()
    {
        var json = ChannelsListResponse("UCabc123", "Deep Field Studios", "@deepfield", "https://yt3.ggpht.com/a/avatar.jpg");
        var outcome = YouTubeResponseParser.ParseChannel(json, out var metadata);

        Assert.Equal(YouTubeParseOutcome.Success, outcome);
        Assert.NotNull(metadata);
        Assert.Equal("UCabc123", metadata!.ChannelId);
        Assert.Equal("Deep Field Studios", metadata.Name);
        Assert.Equal("@deepfield", metadata.Handle);
        Assert.Equal("https://yt3.ggpht.com/a/avatar.jpg", metadata.AvatarUrl);
        Assert.StartsWith("https://www.youtube.com/@deepfield", metadata.CanonicalUrl);
        Assert.NotNull(metadata.RetrievedAt);
    }

    [Fact]
    public void Parser_uses_channel_id_url_when_no_handle()
    {
        var json = ChannelsListResponse("UCabc123", "No Handle Channel", null, null);
        var outcome = YouTubeResponseParser.ParseChannel(json, out var metadata);

        Assert.Equal(YouTubeParseOutcome.Success, outcome);
        Assert.Equal("https://www.youtube.com/channel/UCabc123", metadata!.CanonicalUrl);
        Assert.Null(metadata.Handle);
    }
    [Fact]
    public void Parser_returns_empty_for_valid_json_with_no_items()
    {
        var outcome = YouTubeResponseParser.ParseChannel("{\"items\": []}", out var metadata);
        Assert.Equal(YouTubeParseOutcome.Empty, outcome);
        Assert.Null(metadata);
    }

    [Fact]
    public void Parser_returns_malformed_for_non_json()
    {
        var outcome = YouTubeResponseParser.ParseChannel("<<<not json>>>", out var metadata);
        Assert.Equal(YouTubeParseOutcome.Malformed, outcome);
        Assert.Null(metadata);
    }

    [Fact]
    public void Parser_returns_malformed_for_missing_items()
    {
        var outcome = YouTubeResponseParser.ParseChannel("{}", out var metadata);
        Assert.Equal(YouTubeParseOutcome.Malformed, outcome);
        Assert.Null(metadata);
    }

    [Fact]
    public void Parser_prefers_high_then_medium_thumbnail()
    {
        var json = """
        {
          "items": [{
            "id": "UC123",
            "snippet": { "title": "T", "thumbnails": { "medium": { "url": "https://m.jpg" }, "high": { "url": "https://h.jpg" } } }
          }]
        }
        """;
        YouTubeResponseParser.ParseChannel(json, out var metadata);
        Assert.Equal("https://h.jpg", metadata!.AvatarUrl);
    }

    // ── Service: happy path ───────────────────────────────────────────────────

    [Fact]
    public async Task Service_resolves_channel_id_url()
    {
        const string channelId = "UC_x5XG1OV2P6uZZ5FSM9Ttw";
        var handler = Respond(req =>
        {
            Assert.True(req.Headers.TryGetValues("x-goog-api-key", out var values));
            Assert.Contains("test-key", values);
            Assert.False(req.RequestUri!.Query.Contains("test-key"), "key must never appear in the URL query");
            return JsonResponse(HttpStatusCode.OK, ChannelsListResponse(channelId, "Resolved Channel"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("test-key"));
        var service = CreateService(handler, secrets);

        var result = await service.ResolveChannelAsync($"https://www.youtube.com/channel/{channelId}");

        Assert.Equal(channelId, result.ChannelId);
        Assert.Equal("Resolved Channel", result.Name);
    }

    [Fact]
    public async Task Service_resolves_handle_url_with_forHandle()
    {
        var sentUri = "";
        var handler = Respond(req =>
        {
            sentUri = req.RequestUri!.ToString();
            return JsonResponse(HttpStatusCode.OK, ChannelsListResponse("UChandle", "Handle Channel", "@SomeHandle"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        await service.ResolveChannelAsync("https://www.youtube.com/@SomeHandle");

        Assert.Contains("forHandle=SomeHandle", sentUri);
    }

    [Fact]
    public async Task Service_resolves_user_url_with_forUsername()
    {
        var sentUri = "";
        var handler = Respond(req =>
        {
            sentUri = req.RequestUri!.ToString();
            return JsonResponse(HttpStatusCode.OK, ChannelsListResponse("UCuser", "User Channel"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        await service.ResolveChannelAsync("https://www.youtube.com/user/LegacyUser");

        Assert.Contains("forUsername=LegacyUser", sentUri);
    }

    [Fact]
    public async Task Service_tries_forHandle_then_forUsername_then_search_for_a_custom_name()
    {
        var uris = new List<string>();
        var handler = Respond(req =>
        {
            uris.Add(req.RequestUri!.ToString());
            return uris.Count switch
            {
                1 => JsonResponse(HttpStatusCode.OK, "{\"items\": []}"),
                2 => JsonResponse(HttpStatusCode.OK, "{\"items\": []}"),
                3 => JsonResponse(HttpStatusCode.OK,
                    "{\"items\":[{\"id\":{\"channelId\":\"UCfromsearch\"}}]}"),
                _ => JsonResponse(HttpStatusCode.OK,
                    ChannelsListResponse("UCfromsearch", "Custom Channel", "@CustomName")),
            };
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var result = await service.ResolveChannelAsync("https://www.youtube.com/c/CustomName");

        Assert.Equal(4, uris.Count);
        Assert.Contains("forHandle=CustomName", uris[0]);
        Assert.Contains("forUsername=CustomName", uris[1]);
        Assert.Contains("search?part=snippet&type=channel&maxResults=1&q=CustomName", uris[2]);
        Assert.Contains("channels?part=snippet&id=UCfromsearch", uris[3]);
        Assert.Equal("UCfromsearch", result.ChannelId);
        Assert.Equal("Custom Channel", result.Name);
    }

    [Fact]
    public async Task Service_stops_at_forHandle_without_spending_the_search_quota()
    {
        var uris = new List<string>();
        var handler = Respond(req =>
        {
            uris.Add(req.RequestUri!.ToString());
            return JsonResponse(HttpStatusCode.OK,
                ChannelsListResponse("UChandle", "Handle Channel", "@gabby16bit"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var result = await service.ResolveChannelAsync("https://www.youtube.com/gabby16bit");

        Assert.Single(uris);
        Assert.Contains("forHandle=gabby16bit", uris[0]);
        Assert.Equal("UChandle", result.ChannelId);
    }

    [Fact]
    public async Task Service_retries_forHandle_without_diacritics_and_accepts_an_accent_insensitive_match()
    {
        var queries = new List<string>();
        var handler = Respond(req =>
        {
            queries.Add(req.RequestUri!.Query);
            return queries.Count == 1
                ? JsonResponse(HttpStatusCode.OK, "{\"items\": []}")
                : JsonResponse(HttpStatusCode.OK,
                    ChannelsListResponse("UCastro", "Astro", "@AstroFecond"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var result = await service.ResolveChannelAsync("https://www.youtube.com/@AstroFécond");

        Assert.Equal(2, queries.Count);
        Assert.Contains("forHandle=AstroF%C3%A9cond", queries[0]);
        Assert.Contains("forHandle=AstroFecond", queries[1]);
        Assert.Equal("UCastro", result.ChannelId);
    }

    [Fact]
    public async Task Service_rejects_a_forHandle_result_for_a_different_channel()
    {
        // A diacritics retry must never silently attach another channel.
        var handler = Respond(req =>
        {
            var uri = req.RequestUri!.ToString();
            return uri.Contains("AstroFecond", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK, "{\"items\": []}")
                : JsonResponse(HttpStatusCode.OK,
                    ChannelsListResponse("UCother", "Other", "@SomeoneElse"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@AstroFécond"));

        Assert.Equal(YouTubeApiFailure.ChannelNotFound, ex.Failure);
    }

    [Fact]
    public async Task Service_rejects_a_search_hit_whose_custom_url_does_not_match()
    {
        var requests = 0;
        var handler = Respond(req =>
        {
            requests++;
            return requests switch
            {
                1 or 2 => JsonResponse(HttpStatusCode.OK, "{\"items\": []}"),
                3 => JsonResponse(HttpStatusCode.OK,
                    "{\"items\":[{\"id\":{\"channelId\":\"UCwrong\"}}]}"),
                _ => JsonResponse(HttpStatusCode.OK,
                    ChannelsListResponse("UCwrong", "Wrong channel", "@Unrelated")),
            };
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/c/CustomName"));

        Assert.Equal(YouTubeApiFailure.ChannelNotFound, ex.Failure);
        Assert.Equal(4, requests);
    }

    [Fact]
    public void Name_matching_ignores_case_accents_and_encoding_artifacts()
    {
        var metadata = new ChannelMetadata
        {
            Handle = "@AstroFecond",
            CanonicalUrl = "https://www.youtube.com/@AstroFecond",
        };

        Assert.True(YouTubeService.MatchesRequestedName(metadata, "AstroFécond"));
        Assert.True(YouTubeService.MatchesRequestedName(metadata, "astrofecond"));
        Assert.True(YouTubeService.MatchesRequestedName(metadata, "ASTROFÉCOND"));
        Assert.False(YouTubeService.MatchesRequestedName(metadata, "AstroOther"));
    }

    // ── Service: failure paths ────────────────────────────────────────────────

    [Fact]
    public async Task Service_throws_not_configured_when_key_missing()
    {
        var handler = Respond(new HttpResponseMessage(HttpStatusCode.OK));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(new AppSecrets());
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.NotConfigured, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_invalid_key_on_api_key_invalid()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"badRequest\",\"message\":\"API key not valid\"}],\"status\":\"INVALID_ARGUMENT\",\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}";
        var handler = Respond(JsonResponse(HttpStatusCode.BadRequest, body));

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("bad-key"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.InvalidKey, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_api_not_enabled_on_permission_denied()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"forbidden\"}],\"status\":\"PERMISSION_DENIED\",\"details\":[{\"reason\":\"ACCESS_DENIED\"}]}}";
        var handler = Respond(JsonResponse(HttpStatusCode.Forbidden, body));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.ApiNotEnabled, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_quota_exceeded()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"quotaExceeded\"}],\"status\":\"RESOURCE_EXHAUSTED\"}}";
        var handler = Respond(JsonResponse(HttpStatusCode.Forbidden, body));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.QuotaExceeded, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_channel_not_found_on_empty_items()
    {
        var handler = Respond(JsonResponse(HttpStatusCode.OK, "{\"items\": []}"));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@nobody"));

        Assert.Equal(YouTubeApiFailure.ChannelNotFound, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_unsupported_url_for_unparseable_input()
    {
        var handler = Respond(new HttpResponseMessage(HttpStatusCode.OK));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://example.com/video"));

        Assert.Equal(YouTubeApiFailure.UnsupportedUrl, ex.Failure);
    }

    [Fact]
    public async Task Service_throws_timeout_when_handler_hangs()
    {
        var handler = new HangingHandler();
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var secrets = new SecretsStore(Path.Combine(dir, "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = new YouTubeService(() => new HttpClient(handler) { BaseAddress = YouTubeService.ApiBaseUri }, secrets, TimeSpan.FromMilliseconds(200));

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.Timeout, ex.Failure);
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Service_throws_network_failure_on_http_request_exception()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("no network"));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.Equal(YouTubeApiFailure.NetworkFailure, ex.Failure);
    }

    // ── Key leakage guard ─────────────────────────────────────────────────────

    [Fact]
    public async Task Service_never_sends_the_key_in_the_query_string()
    {
        const string channelId = "UC_x5XG1OV2P6uZZ5FSM9Ttw";
        var leaked = false;
        var handler = Respond(req =>
        {
            leaked |= req.RequestUri!.Query.Contains("secret-key-123");
            return JsonResponse(HttpStatusCode.OK, ChannelsListResponse(channelId, "Safe"));
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("secret-key-123"));
        var service = CreateService(handler, secrets);

        await service.ResolveChannelAsync($"https://www.youtube.com/channel/{channelId}");

        Assert.False(leaked, "The API key appeared in the request URL query string.");
    }

    [Fact]
    public async Task Service_exception_message_never_contains_the_key()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"badRequest\",\"message\":\"API key not valid\"}],\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}";
        var handler = Respond(JsonResponse(HttpStatusCode.BadRequest, body));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("supersecret-leak-me-not"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync("https://www.youtube.com/@x"));

        Assert.DoesNotContain("supersecret-leak-me-not", ex.Message);
        Assert.DoesNotContain("supersecret-leak-me-not", ex.ToString());
    }

    [Fact]
    public async Task Service_exception_message_never_contains_the_channel_url()
    {
        var body = "{\"error\":{\"errors\":[{\"reason\":\"badRequest\",\"message\":\"API key not valid\"}],\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}";
        var handler = Respond(JsonResponse(HttpStatusCode.BadRequest, body));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var url = "https://www.youtube.com/@SecretChannel";
        var ex = await Assert.ThrowsAsync<YouTubeApiException>(
            () => service.ResolveChannelAsync(url));

        Assert.DoesNotContain("SecretChannel", ex.Message);
        Assert.DoesNotContain(url, ex.Message);
    }

    // ── Connection test ───────────────────────────────────────────────────────

    [Fact]
    public async Task Test_connection_succeeds_with_valid_key()
    {
        var handler = Respond(req =>
        {
            Assert.Contains("channels?part=snippet&id=", req.RequestUri!.ToString());
            return JsonResponse(HttpStatusCode.OK, "{\"items\":[{\"id\":\"UC_x5XG1OV2P6uZZ5FSM9Ttw\"}]}");
        });

        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("good-key"));
        var service = CreateService(handler, secrets);

        var ok = await service.TestConnectionAsync();

        Assert.True(ok);
    }

    [Fact]
    public async Task Test_connection_does_not_persist_an_explicit_key()
    {
        var handler = Respond(_ =>
            JsonResponse(HttpStatusCode.OK, "{\"items\":[{\"id\":\"UC_x5XG1OV2P6uZZ5FSM9Ttw\"}]}"));

        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var store = new SecretsStore(Path.Combine(dir, "secrets.json"));
        var service = CreateService(handler, store);

        await service.TestConnectionAsync("temp-key");

        Assert.False(service.IsConfigured, "The one-off test key must not be persisted.");
        Assert.False(File.Exists(store.Path), "The secrets file must not be created for a one-off test key.");
    }

    [Fact]
    public async Task Test_connection_reports_invalid_key()
    {
        var body = "{\"error\":{\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}";
        var handler = Respond(JsonResponse(HttpStatusCode.BadRequest, body));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("bad"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(() => service.TestConnectionAsync());

        Assert.Equal(YouTubeApiFailure.InvalidKey, ex.Failure);
    }

    [Fact]
    public async Task Test_connection_reports_network_failure()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("offline"));
        var secrets = new SecretsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "secrets.json"));
        await secrets.SaveAsync(WithKey("k"));
        var service = CreateService(handler, secrets);

        var ex = await Assert.ThrowsAsync<YouTubeApiException>(() => service.TestConnectionAsync());

        Assert.Equal(YouTubeApiFailure.NetworkFailure, ex.Failure);
    }
}
