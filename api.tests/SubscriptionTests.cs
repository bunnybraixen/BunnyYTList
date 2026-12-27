using System.Net;
using System.Net.Http.Json;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.YouTube;

namespace BunnyYTList.Api.Tests;

public class SubscriptionTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _browser;

    public SubscriptionTests() => _browser = _factory.CreateBrowser();

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Requires_login()
    {
        var response = await _browser.GetAsync("/api/subscriptions");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Returns_channels_using_the_decrypted_token()
    {
        await ApiFactory.LoginAsync(_browser);

        var channels = await _browser.GetFromJsonAsync<List<YouTubeChannel>>("/api/subscriptions");

        Assert.Equal(_factory.YouTube.Channels, channels);
        Assert.Equal(["refresh-1"], _factory.YouTube.TokensUsed);
    }

    [Fact]
    public async Task Expired_permission_asks_to_reconnect_until_the_next_login()
    {
        await ApiFactory.LoginAsync(_browser);
        _factory.YouTube.Error = YouTubeError.ReconnectRequired;

        var response = await _browser.GetAsync("/api/subscriptions");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("reconnect_required", await response.Content.ReadAsStringAsync());
        Assert.True((await _browser.GetFromJsonAsync<MeResponse>("/api/me"))!.NeedsReconnect);

        _factory.YouTube.Error = null;
        _factory.RefreshToken = "refresh-2";
        await ApiFactory.LoginAsync(_browser);

        Assert.False((await _browser.GetFromJsonAsync<MeResponse>("/api/me"))!.NeedsReconnect);
        await _browser.GetAsync("/api/subscriptions");
        Assert.Equal("refresh-2", _factory.YouTube.TokensUsed.Last());
    }

    [Fact]
    public async Task Exhausted_quota_is_reported()
    {
        await ApiFactory.LoginAsync(_browser);
        _factory.YouTube.Error = YouTubeError.QuotaExceeded;

        var response = await _browser.GetAsync("/api/subscriptions");

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains("quota_exceeded", await response.Content.ReadAsStringAsync());
    }
}
