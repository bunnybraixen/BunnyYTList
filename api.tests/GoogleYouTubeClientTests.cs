using System.Net;
using BunnyYTList.Api.YouTube;
using Google.Apis.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace BunnyYTList.Api.Tests;

// Tests our real client against simulated HTTP answers from Google.
public class GoogleYouTubeClientTests
{
    private readonly FakeQuota _quota = new();

    private const string Token = """{"access_token":"access","token_type":"Bearer","expires_in":3600}""";

    [Fact]
    public async Task Reads_every_page_of_subscriptions()
    {
        var client = CreateClient(request =>
        {
            var pageToken = QueryHelpers.ParseQuery(request.RequestUri!.Query).GetValueOrDefault("pageToken");
            return FakeHttpHandler.Json(pageToken == "page2"
                ? $$"""{"items":[{{Item("UC2", "Dos")}}]}"""
                : $$"""{"nextPageToken":"page2","items":[{{Item("UC1", "Uno")}}]}""");
        });

        var channels = await client.GetSubscriptionsAsync("refresh", default);

        Assert.Equal([new("UC1", "Uno", "https://img/UC1"), new("UC2", "Dos", "https://img/UC2")], channels);
        Assert.Equal(2, _quota.Units);
    }

    [Fact]
    public async Task Account_without_subscriptions_returns_an_empty_list()
    {
        var client = CreateClient(_ => FakeHttpHandler.Json("""{"items":[]}"""));

        Assert.Empty(await client.GetSubscriptionsAsync("refresh", default));
    }

    [Theory]
    [InlineData("quotaExceeded", YouTubeError.QuotaExceeded)]
    [InlineData("insufficientPermissions", YouTubeError.ReconnectRequired)]
    [InlineData("somethingElse", YouTubeError.Unavailable)]
    public async Task Translates_api_errors(string reason, YouTubeError expected)
    {
        var client = CreateClient(_ => FakeHttpHandler.Json(
            $$$"""{"error":{"code":403,"message":"x","errors":[{"reason":"{{{reason}}}","message":"x"}]}}""",
            HttpStatusCode.Forbidden));

        var error = await Assert.ThrowsAsync<YouTubeException>(() => client.GetSubscriptionsAsync("refresh", default));

        Assert.Equal(expected, error.Error);
    }

    [Fact]
    public async Task Expired_refresh_token_requires_reconnecting()
    {
        var client = CreateClient(
            _ => throw new InvalidOperationException("The API should not be called"),
            _ => FakeHttpHandler.Json("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest));

        var error = await Assert.ThrowsAsync<YouTubeException>(() => client.GetSubscriptionsAsync("refresh", default));

        Assert.Equal(YouTubeError.ReconnectRequired, error.Error);
    }

    [Fact]
    public async Task Revoking_an_expired_token_is_not_an_error()
    {
        var client = CreateClient(
            _ => throw new InvalidOperationException("The API should not be called"),
            _ => FakeHttpHandler.Json("""{"error":"invalid_token"}""", HttpStatusCode.BadRequest));

        await client.RevokeAsync("refresh", default);
    }

    [Fact]
    public async Task Asks_for_channels_in_groups_of_50()
    {
        var requests = new List<Uri>();
        var client = CreateClient(request =>
        {
            requests.Add(request.RequestUri!);
            return FakeHttpHandler.Json("""{"items":[{"id":"UC1","contentDetails":{"relatedPlaylists":{"uploads":"UU1"}}}]}""");
        });

        var ids = Enumerable.Range(1, 120).Select(i => $"UC{i}").ToList();
        var playlists = await client.GetUploadsPlaylistsAsync("refresh", ids, default);

        Assert.Equal("UU1", playlists["UC1"]);
        Assert.False(playlists.ContainsKey("UC2")); // YouTube did not return it: the channel no longer exists
        Assert.Equal(3, requests.Count);
        Assert.Equal(3, _quota.Units);
        Assert.All(requests, uri => Assert.Contains("maxResults=50", uri.Query));
    }

    [Fact]
    public async Task Reads_uploads_only_until_the_start_of_the_range()
    {
        var client = CreateClient(Pages(
            [Upload("v1", "2026-05-20T10:00:00Z"), Upload("private", null), Upload("v2", "2026-05-19T10:00:00Z")],
            [Upload("v3", "2026-05-18T10:00:00Z"), Upload("old", "2026-05-01T10:00:00Z")],
            [Upload("older", "2026-04-01T10:00:00Z")],
            [Upload("oldest", "2026-03-01T10:00:00Z")]));

        var uploads = await client.GetUploadsAsync(
            "refresh", "UU1", new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc), new HashSet<string>(), default);

        Assert.Equal(["v1", "v2", "v3"], uploads.Select(u => u.VideoId));
        Assert.Equal(new DateTime(2026, 5, 20, 10, 0, 0, DateTimeKind.Utc), uploads[0].PublishedAt);
        Assert.Equal(3, _quota.Units); // the third page is all old, so the fourth is never read
    }

    [Fact]
    public async Task Stops_reading_uploads_at_a_known_video()
    {
        var client = CreateClient(Pages(
            [Upload("new", "2026-05-20T10:00:00Z"), Upload("known", "2026-05-19T10:00:00Z")],
            [Upload("v3", "2026-05-18T10:00:00Z")]));

        await client.GetUploadsAsync("refresh", "UU1", DateTime.UnixEpoch, new HashSet<string> { "known" }, default);

        Assert.Equal(1, _quota.Units);
    }

    [Fact]
    public async Task Channel_without_uploads_returns_an_empty_list()
    {
        var client = CreateClient(_ => FakeHttpHandler.Json(
            """{"error":{"code":404,"message":"x","errors":[{"reason":"playlistNotFound","message":"x"}]}}""",
            HttpStatusCode.NotFound));

        Assert.Empty(await client.GetUploadsAsync("refresh", "UU1", DateTime.UnixEpoch, new HashSet<string>(), default));
    }

    [Fact]
    public async Task Reads_durations_and_leaves_live_streams_without_one()
    {
        var client = CreateClient(_ => FakeHttpHandler.Json("""
            {"items":[
              {"id":"v1","snippet":{"title":"Largo"},"contentDetails":{"duration":"PT1H2M3S"}},
              {"id":"v2","snippet":{"title":"Un día"},"contentDetails":{"duration":"P1DT1S"}},
              {"id":"live","snippet":{"title":"En vivo"},"contentDetails":{"duration":"P0D"}}]}
            """));

        var videos = await client.GetVideosAsync("refresh", ["v1", "v2", "live", "deleted"], default);

        Assert.Equal([3723, 86401, null], videos.Select(v => v.DurationSeconds));
    }

    [Fact]
    public async Task Creates_a_playlist_and_adds_a_video()
    {
        var bodies = new List<string>();
        var client = CreateClient(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            bodies.Add(ReadBody(request));
            return FakeHttpHandler.Json("""{"id":"PL1"}""");
        });

        var id = await client.CreatePlaylistAsync("refresh", "BunnyList", "private", default);
        await client.AddToPlaylistAsync("refresh", id, "v1", default);

        Assert.Equal("PL1", id);
        Assert.Contains("\"title\":\"BunnyList\"", bodies[0]);
        Assert.Contains("\"privacyStatus\":\"private\"", bodies[0]);
        Assert.Contains("\"playlistId\":\"PL1\"", bodies[1]);
        Assert.Contains("\"videoId\":\"v1\"", bodies[1]);
        Assert.Equal(100, _quota.Units);
    }

    [Theory]
    [InlineData("videoNotFound", YouTubeError.VideoUnavailable)]
    [InlineData("playlistNotFound", YouTubeError.PlaylistNotFound)]
    public async Task Tells_apart_a_missing_video_and_a_missing_playlist(string reason, YouTubeError expected)
    {
        var client = CreateClient(_ => FakeHttpHandler.Json(
            $$$"""{"error":{"code":404,"message":"x","errors":[{"reason":"{{{reason}}}","message":"x"}]}}""",
            HttpStatusCode.NotFound));

        var error = await Assert.ThrowsAsync<YouTubeException>(
            () => client.AddToPlaylistAsync("refresh", "PL1", "v1", default));

        Assert.Equal(expected, error.Error);
    }

    [Fact]
    public async Task Writes_are_never_repeated_automatically()
    {
        var calls = 0;
        var client = CreateClient(_ =>
        {
            calls++;
            return FakeHttpHandler.Json("{}", HttpStatusCode.ServiceUnavailable);
        });

        await Assert.ThrowsAsync<YouTubeException>(() => client.AddToPlaylistAsync("refresh", "PL1", "v1", default));

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Deletes_a_playlist()
    {
        HttpRequestMessage? sent = null;
        var client = CreateClient(request =>
        {
            sent = request;
            return new HttpResponseMessage(HttpStatusCode.NoContent) { Content = new StringContent("") };
        });

        await client.DeletePlaylistAsync("refresh", "PL1", default);

        Assert.Equal(HttpMethod.Delete, sent!.Method);
        Assert.Contains("id=PL1", sent.RequestUri!.Query);
    }

    // The Google library compresses the body.
    private static string ReadBody(HttpRequestMessage request)
    {
        var stream = request.Content!.ReadAsStream();
        if (request.Content.Headers.ContentEncoding.Contains("gzip"))
            stream = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        return new StreamReader(stream).ReadToEnd();
    }

    // Simulates a playlist with several pages: the token of each page is its number.
    private static Func<HttpRequestMessage, HttpResponseMessage> Pages(params string[][] pages) => request =>
    {
        var token = QueryHelpers.ParseQuery(request.RequestUri!.Query).GetValueOrDefault("pageToken").ToString();
        var index = token == "" ? 0 : int.Parse(token);
        var next = index + 1 < pages.Length ? $"\"nextPageToken\":\"{index + 1}\"," : "";
        return FakeHttpHandler.Json($"{{{next}\"items\":[{string.Join(",", pages[index])}]}}");
    };

    private static string Upload(string id, string? publishedAt)
    {
        var date = publishedAt is null ? "" : $",\"videoPublishedAt\":\"{publishedAt}\"";
        return $"{{\"contentDetails\":{{\"videoId\":\"{id}\"{date}}}}}";
    }

    private static string Item(string id, string title) => $$$"""
        {"snippet":{"title":"{{{title}}}","resourceId":{"channelId":"{{{id}}}"},
                    "thumbnails":{"default":{"url":"https://img/{{{id}}}"} } } }
        """;

    private GoogleYouTubeClient CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> youtube,
        Func<HttpRequestMessage, HttpResponseMessage>? oauth = null)
    {
        oauth ??= _ => FakeHttpHandler.Json(Token);
        var handler = new FakeHttpHandler(request =>
            request.RequestUri!.Host == "oauth2.googleapis.com" ? oauth(request) : youtube(request));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Google:ClientId"] = "client-id",
            ["Google:ClientSecret"] = "client-secret",
        }).Build();

        return new GoogleYouTubeClient(config, new FakeGoogleHttp(handler), _quota, NullLogger<GoogleYouTubeClient>.Instance);
    }

    private class FakeQuota : IQuotaTracker
    {
        public int Units { get; private set; }

        public Task AddAsync(int units, CancellationToken ct)
        {
            Units += units;
            return Task.CompletedTask;
        }
    }

    private class FakeGoogleHttp(HttpMessageHandler handler) : HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => handler;
    }
}
