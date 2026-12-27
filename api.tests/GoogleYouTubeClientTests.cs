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

    private static string Item(string id, string title) => $$$"""
        {"snippet":{"title":"{{{title}}}","resourceId":{"channelId":"{{{id}}}"},
                    "thumbnails":{"default":{"url":"https://img/{{{id}}}"} } } }
        """;

    private static GoogleYouTubeClient CreateClient(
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

        return new GoogleYouTubeClient(config, new FakeGoogleHttp(handler), NullLogger<GoogleYouTubeClient>.Instance);
    }

    private class FakeGoogleHttp(HttpMessageHandler handler) : HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => handler;
    }
}
