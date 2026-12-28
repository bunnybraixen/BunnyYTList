using System.Net;
using System.Net.Http.Json;
using BunnyYTList.Api.Auth;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Tests;

// xUnit creates a new instance per test, so every test gets its own API and database.
public class AuthTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _browser;

    public AuthTests() => _browser = _factory.CreateBrowser();

    public Task InitializeAsync() => Task.CompletedTask;
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Login_asks_Google_for_offline_access_and_minimum_scopes()
    {
        var response = await _browser.GetAsync("/api/auth/login");

        var url = response.Headers.Location!;
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.Equal("accounts.google.com", url.Host);
        Assert.Equal("https://bunny.test/api/auth/google/callback", query["redirect_uri"]);
        Assert.Equal("offline", query["access_type"]);
        Assert.Equal("select_account consent", query["prompt"]);
        Assert.Equal($"openid email {AuthSetup.YouTubeScope}", query["scope"]);
        Assert.NotEmpty(query["state"].ToString());
    }

    [Fact]
    public async Task Allowed_user_gets_a_safe_session_cookie()
    {
        var response = await ApiFactory.LoginAsync(_browser);

        Assert.Equal("/", response.Headers.Location!.ToString());
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("bunny_session="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);

        var me = await _browser.GetFromJsonAsync<MeResponse>("/api/me");
        Assert.Equal(new MeResponse("me@example.com", NeedsReconnect: false), me);
    }

    [Fact]
    public async Task Refresh_token_is_encrypted_in_the_database()
    {
        await ApiFactory.LoginAsync(_browser);

        var user = await _factory.QueryDbAsync(db => db.Users.SingleAsync());
        var keys = await _factory.QueryDbAsync(db => db.DataProtectionKeys.ToListAsync());

        Assert.DoesNotContain("refresh-1", user.EncryptedRefreshToken);
        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.Contains("EncryptedData", key.Xml));
    }

    [Fact]
    public async Task Refresh_token_can_be_read_after_a_restart()
    {
        await ApiFactory.LoginAsync(_browser);
        var encrypted = (await _factory.QueryDbAsync(db => db.Users.SingleAsync())).EncryptedRefreshToken;

        // Not disposed with DisposeAsync: that would delete the database shared with _factory.
        var restarted = new ApiFactory { ConnectionString = _factory.ConnectionString };
        var protector = (TokenProtector)restarted.Services.GetService(typeof(TokenProtector))!;

        Assert.Equal("refresh-1", protector.Decrypt(encrypted));
    }

    [Fact]
    public async Task Email_outside_the_list_is_rejected()
    {
        _factory.Email = "stranger@example.com";

        var response = await ApiFactory.LoginAsync(_browser);

        Assert.Equal("/?error=not_allowed", response.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _browser.GetAsync("/api/me")).StatusCode);
        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Login_without_the_YouTube_permission_is_rejected()
    {
        _factory.GrantedScope = "openid email";

        var response = await ApiFactory.LoginAsync(_browser);

        Assert.Equal("/?error=missing_permission", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Callback_with_a_false_state_is_rejected()
    {
        await _browser.GetAsync("/api/auth/login");

        var response = await _browser.GetAsync("/api/auth/google/callback?code=abc&state=false");

        Assert.Equal("/?error=login_failed", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Callback_with_the_state_of_another_browser_is_rejected()
    {
        var login = await _factory.CreateBrowser().GetAsync("/api/auth/login");
        var state = QueryHelpers.ParseQuery(login.Headers.Location!.Query)["state"].ToString();

        var response = await _browser.GetAsync(
            $"/api/auth/google/callback?code=abc&state={Uri.EscapeDataString(state)}");

        Assert.Equal("/?error=login_failed", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Writes_without_the_csrf_header_are_rejected()
    {
        await ApiFactory.LoginAsync(_browser);
        _browser.DefaultRequestHeaders.Remove("X-BunnyYTList");

        var response = await _browser.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Logout_closes_the_session()
    {
        await ApiFactory.LoginAsync(_browser);

        await _browser.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _browser.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task User_can_disconnect_even_if_the_encryption_key_was_lost()
    {
        await ApiFactory.LoginAsync(_browser);
        await _factory.QueryDbAsync(db => db.Users.ExecuteUpdateAsync(
            set => set.SetProperty(u => u.EncryptedRefreshToken, "unreadable")));

        var response = await _browser.DeleteAsync("/api/auth/connection");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Answers_are_never_cached()
    {
        var response = await _browser.GetAsync("/api/me");

        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Disconnect_revokes_the_token_and_deletes_the_user()
    {
        await ApiFactory.LoginAsync(_browser);

        await _browser.DeleteAsync("/api/auth/connection");

        Assert.Equal(["refresh-1"], _factory.YouTube.RevokedTokens);
        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Users.CountAsync()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _browser.GetAsync("/api/me")).StatusCode);
    }
}
