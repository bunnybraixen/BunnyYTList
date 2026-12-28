using System.Net;
using System.Net.Http.Json;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.Sync;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Tests;

public class SyncTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _browser;
    private readonly FakeYouTubeClient _youtube;
    private readonly DateTime _now = DateTime.UtcNow;

    public SyncTests()
    {
        _browser = _factory.CreateBrowser();
        _youtube = _factory.YouTube;
        _youtube.AddChannel("UC1", "Uno");
        _youtube.AddChannel("UC2", "Dos");
        _youtube.AddVideo("v1", "UC1", _now.AddDays(-1));
        _youtube.AddVideo("v2", "UC2", _now.AddDays(-2));
    }

    public Task InitializeAsync() => ApiFactory.LoginAsync(_browser);
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Saves_channels_and_videos_of_the_last_three_weeks()
    {
        _youtube.AddVideo("old", "UC1", _now.AddDays(-22));

        await _factory.SyncAsync();

        Assert.Equal(2, await _factory.QueryDbAsync(db => db.Subscriptions.CountAsync()));
        Assert.Equal(["v1", "v2"], await VideoIdsAsync());
        Assert.Equal("refresh-1", _youtube.LastToken); // the token was decrypted correctly
    }

    [Fact]
    public async Task Second_sync_only_asks_for_the_new_video()
    {
        await _factory.SyncAsync();
        _youtube.VideoDetailsAsked.Clear();
        _youtube.AddVideo("v3", "UC1", _now);

        await _factory.SyncAsync();

        Assert.Equal(["v3"], _youtube.VideoDetailsAsked);
        Assert.Equal(["v1", "v2", "v3"], await VideoIdsAsync());
    }

    [Fact]
    public async Task Next_day_notices_new_titles_and_deleted_videos()
    {
        await _factory.SyncAsync();
        _youtube.AddVideo("v1", "UC1", _now.AddDays(-1), title: "Título nuevo");
        _youtube.RemoveVideo("v2");
        _factory.Clock.Offset = TimeSpan.FromHours(25);

        await _factory.SyncAsync();

        Assert.Equal(["v1"], await VideoIdsAsync());
        Assert.Equal("Título nuevo", await _factory.QueryDbAsync(db => db.Videos.Select(v => v.Title).SingleAsync()));
    }

    [Fact]
    public async Task Live_stream_gets_its_duration_when_it_ends()
    {
        _youtube.AddVideo("live", "UC1", _now, seconds: null);
        await _factory.SyncAsync();
        _youtube.AddVideo("live", "UC1", _now, seconds: 7200);

        await _factory.SyncAsync();

        Assert.Equal(7200, await _factory.QueryDbAsync(
            db => db.Videos.Where(v => v.Id == "live").Select(v => v.DurationSeconds).SingleAsync()));
    }

    [Fact]
    public async Task Videos_older_than_three_weeks_are_deleted()
    {
        await _factory.SyncAsync();
        _factory.Clock.Offset = TimeSpan.FromDays(19.5); // v2 is now 21.5 days old

        await _factory.SyncAsync();

        Assert.Equal(["v1"], await VideoIdsAsync());
    }

    [Fact]
    public async Task Data_that_cannot_be_refreshed_is_deleted_before_30_days()
    {
        await _factory.SyncAsync();

        await _factory.QueryDbAsync(async db =>
        {
            await SyncService.DeleteExpiredDataAsync(db, _now.AddDays(29.5), default);
            return true;
        });

        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Channels.CountAsync()));
        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Subscriptions.CountAsync()));
        Assert.Empty(await VideoIdsAsync());
    }

    [Fact]
    public async Task Unsubscribed_channel_disappears_with_its_videos()
    {
        await _factory.SyncAsync();
        _youtube.RemoveChannel("UC2");

        await _factory.SyncAsync();

        Assert.Equal(["UC1"], await _factory.QueryDbAsync(db => db.Channels.Select(c => c.Id).ToListAsync()));
        Assert.Equal(["v1"], await VideoIdsAsync());
    }

    [Fact]
    public async Task One_broken_channel_does_not_stop_the_others()
    {
        _youtube.BrokenChannels.Add("UC1");

        await _factory.SyncAsync();

        Assert.Equal(["v2"], await VideoIdsAsync());
        Assert.Null((await UserAsync()).LastSyncError);
    }

    [Fact]
    public async Task Failed_sync_reports_the_error_and_the_next_one_recovers()
    {
        _youtube.VideoDetailsError = YouTubeError.QuotaExceeded;
        await _factory.SyncAsync();

        var user = await UserAsync();
        Assert.Equal(YouTubeError.QuotaExceeded, user.LastSyncError);
        Assert.Null(user.LastSyncedAt);
        Assert.Empty(await VideoIdsAsync());

        _youtube.VideoDetailsError = null;
        await _factory.SyncAsync();

        Assert.Equal(["v1", "v2"], await VideoIdsAsync());
        Assert.Null((await UserAsync()).LastSyncError);
    }

    [Fact]
    public async Task Expired_permission_asks_to_reconnect_until_the_next_login()
    {
        _youtube.Error = YouTubeError.ReconnectRequired;
        await _factory.SyncAsync();

        Assert.True((await _browser.GetFromJsonAsync<MeResponse>("/api/me"))!.NeedsReconnect);
        var response = await _browser.PostAsync("/api/sync", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("reconnect_required", await response.Content.ReadAsStringAsync());

        _youtube.Error = null;
        _factory.RefreshToken = "refresh-2";
        await ApiFactory.LoginAsync(_browser);
        await _factory.SyncAsync();

        Assert.False((await _browser.GetFromJsonAsync<MeResponse>("/api/me"))!.NeedsReconnect);
        Assert.Equal("refresh-2", _youtube.LastToken);
    }

    [Fact]
    public async Task Disconnect_deletes_channels_and_videos_too()
    {
        await _factory.SyncAsync();

        await _browser.DeleteAsync("/api/auth/connection");

        Assert.Equal(0, await _factory.QueryDbAsync(db => db.Channels.CountAsync()));
        Assert.Empty(await VideoIdsAsync());
    }

    [Fact]
    public async Task Endpoint_syncs_in_the_background()
    {
        var response = await _browser.PostAsync("/api/sync", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var status = await WaitForSyncAsync();

        Assert.NotNull(status.LastSyncedAt);
        Assert.Null(status.Error);
        Assert.Equal(["v1", "v2"], await VideoIdsAsync());
    }

    [Fact]
    public async Task Only_if_stale_skips_a_recent_sync()
    {
        await _factory.SyncAsync();
        var first = (await UserAsync()).LastSyncedAt;

        await _browser.PostAsync("/api/sync?onlyIfStale=true", null);
        await WaitForSyncAsync();
        Assert.Equal(first, (await UserAsync()).LastSyncedAt);

        _factory.Clock.Offset = TimeSpan.FromHours(7);
        await _browser.PostAsync("/api/sync?onlyIfStale=true", null);
        await WaitForSyncAsync();
        Assert.NotEqual(first, (await UserAsync()).LastSyncedAt);
    }

    [Fact]
    public async Task Server_syncs_stale_users_when_it_starts()
    {
        // The user exists and was never synced. The server wakes up, without anyone asking for a sync.
        var restarted = new ApiFactory { ConnectionString = _factory.ConnectionString };
        restarted.YouTube.AddChannel("UC1", "Uno");
        _ = restarted.Services;

        for (var i = 0; i < 100 && (await UserAsync()).LastSyncedAt is null; i++)
            await Task.Delay(50);

        Assert.NotNull((await UserAsync()).LastSyncedAt);
    }

    [Fact]
    public async Task Quota_is_added_up_even_with_simultaneous_calls()
    {
        var tracker = (IQuotaTracker)_factory.Services.GetService(typeof(IQuotaTracker))!;

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => tracker.AddAsync(3, default)));

        var status = await _browser.GetFromJsonAsync<SyncStatus>("/api/sync");
        Assert.Equal(60, status!.QuotaUsed);
    }

    private async Task<SyncStatus> WaitForSyncAsync()
    {
        for (var i = 0; i < 100; i++)
        {
            var status = await _browser.GetFromJsonAsync<SyncStatus>("/api/sync");
            if (!status!.IsRunning)
                return status;
            await Task.Delay(50);
        }
        throw new TimeoutException("The sync did not end");
    }

    private Task<User> UserAsync() => _factory.QueryDbAsync(db => db.Users.SingleAsync());

    private Task<List<string>> VideoIdsAsync() =>
        _factory.QueryDbAsync(db => db.Videos.OrderBy(v => v.Id).Select(v => v.Id).ToListAsync());
}
