using System.Net;
using System.Net.Http.Json;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.Playlists;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Tests;

public class PlaylistTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _browser;
    private readonly FakeYouTubeClient _youtube;

    public PlaylistTests()
    {
        _browser = _factory.CreateBrowser();
        _youtube = _factory.YouTube;
    }

    public Task InitializeAsync() => ApiFactory.LoginAsync(_browser);
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Creates_the_playlist_with_the_videos_in_order()
    {
        var job = await CreateAsync(["b", "a", "c", "a"]);

        var playlist = Assert.Single(_youtube.Playlists);
        Assert.Equal(("completed", null, playlist.Key), (job.Status, job.Error, job.PlaylistId));
        Assert.Equal("BunnyList", playlist.Value.Title);
        Assert.Equal("private", playlist.Value.Privacy);
        Assert.Equal(["b", "a", "c"], playlist.Value.VideoIds); // the repeated one goes only once
        Assert.Equal(0, job.RetryCost);
    }

    [Fact]
    public async Task Preview_shows_the_cost_and_playlists_with_the_same_name()
    {
        _youtube.Playlists["PL-old"] = new("bunnylist ", "x", "y");
        _youtube.Playlists["PL-other"] = new("Música", "z");

        var response = await _browser.PostAsJsonAsync("/api/playlists/preview", new PreviewRequest("BunnyList", 30));
        var preview = await response.Content.ReadFromJsonAsync<PreviewResponse>();

        Assert.Equal((1550, 50, 10_000), (preview!.Cost, preview.ReplaceCost, preview.QuotaLimit));
        Assert.Equal([new YouTubePlaylist("PL-old", "bunnylist ", 2)], preview.SameName);
        Assert.Equal(2, _youtube.Playlists.Count); // looking changes nothing
    }

    [Fact]
    public async Task Replaces_only_the_chosen_playlist()
    {
        _youtube.Playlists["PL-old"] = new("BunnyList", "x");
        _youtube.Playlists["PL-keep"] = new("BunnyList", "y");

        var job = await CreateAsync(["a"], replace: "PL-old");

        Assert.Equal("completed", job.Status);
        Assert.False(job.OldPlaylistPending);
        Assert.DoesNotContain("PL-old", _youtube.Playlists.Keys);
        Assert.Contains("PL-keep", _youtube.Playlists.Keys);
        Assert.Equal(["a"], _youtube.Playlists[job.PlaylistId!].VideoIds);
    }

    [Theory]
    [InlineData("PL-music")]    // the user's, but with another name
    [InlineData("PL-stranger")] // does not exist
    public async Task Refuses_to_delete_a_playlist_with_another_name(string id)
    {
        _youtube.Playlists["PL-music"] = new("Música", "z");

        var response = await PostAsync(["a"], replace: id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["PL-music"], _youtube.Playlists.Keys);
    }

    [Fact]
    public async Task Failed_video_keeps_the_old_playlist_and_can_be_retried_alone()
    {
        _youtube.Playlists["PL-old"] = new("BunnyList", "x");
        _youtube.AddErrors["b"] = YouTubeError.Unavailable;

        var job = await CreateAsync(["a", "b", "c"], replace: "PL-old");

        Assert.Equal("incomplete", job.Status);
        Assert.Equal(["added", "failed", "added"], job.Items.Select(i => i.Status));
        Assert.Equal(100, job.RetryCost); // one video and deleting the old playlist
        Assert.Contains("PL-old", _youtube.Playlists.Keys);

        _youtube.AddErrors.Clear();
        _youtube.AddCalls.Clear();
        job = await RetryAsync(job.Id);

        Assert.Equal("completed", job.Status);
        Assert.Equal(["b"], _youtube.AddCalls);
        Assert.Equal(["a", "c", "b"], _youtube.Playlists[job.PlaylistId!].VideoIds);
        Assert.DoesNotContain("PL-old", _youtube.Playlists.Keys);
    }

    [Fact]
    public async Task Retry_does_not_duplicate_a_video_whose_answer_was_lost()
    {
        _youtube.LostAnswers.Add("a");

        var job = await CreateAsync(["a", "b"]);
        Assert.Equal("failed", job.Items[0].Status);

        job = await RetryAsync(job.Id);

        Assert.Equal("completed", job.Status);
        Assert.Equal(["a", "b"], _youtube.Playlists[job.PlaylistId!].VideoIds);
    }

    [Fact]
    public async Task Exhausted_quota_stops_and_continues_another_day()
    {
        _youtube.AddErrors["b"] = YouTubeError.QuotaExceeded;

        var job = await CreateAsync(["a", "b", "c"]);

        Assert.Equal(("incomplete", "quota_exceeded"), (job.Status, job.Error));
        Assert.Equal(["added", "pending", "pending"], job.Items.Select(i => i.Status));
        Assert.Equal(["a", "b"], _youtube.AddCalls); // "c" was not even tried

        _youtube.AddErrors.Clear();
        job = await RetryAsync(job.Id);

        Assert.Equal("completed", job.Status);
        Assert.Equal(["a", "b", "c"], Assert.Single(_youtube.Playlists).Value.VideoIds);
    }

    [Fact]
    public async Task Deleted_video_is_reported_and_does_not_block_the_replacement()
    {
        _youtube.Playlists["PL-old"] = new("BunnyList", "x");
        _youtube.AddErrors["gone"] = YouTubeError.VideoUnavailable;

        var job = await CreateAsync(["a", "gone"], replace: "PL-old");

        Assert.Equal("completed", job.Status);
        Assert.Equal("video_unavailable", job.Items[1].Error);
        Assert.DoesNotContain("PL-old", _youtube.Playlists.Keys);
    }

    [Fact]
    public async Task Old_playlist_survives_if_no_video_could_be_added()
    {
        _youtube.Playlists["PL-old"] = new("BunnyList", "x");
        _youtube.AddErrors["gone"] = YouTubeError.VideoUnavailable;

        var job = await CreateAsync(["gone"], replace: "PL-old");

        Assert.True(job.OldPlaylistPending);
        Assert.Contains("PL-old", _youtube.Playlists.Keys);
    }

    [Fact]
    public async Task Failing_to_delete_the_old_playlist_retries_only_that()
    {
        _youtube.Playlists["PL-old"] = new("BunnyList", "x");
        _youtube.DeleteError = YouTubeError.Unavailable;

        var job = await CreateAsync(["a"], replace: "PL-old");
        Assert.Equal(("incomplete", true, 50), (job.Status, job.OldPlaylistPending, job.RetryCost));

        _youtube.DeleteError = null;
        job = await RetryAsync(job.Id);

        Assert.Equal("completed", job.Status);
        Assert.Equal(["a"], Assert.Single(_youtube.Playlists).Value.VideoIds);
    }

    [Fact]
    public async Task Stops_after_three_failures_in_a_row_to_save_quota()
    {
        string[] ids = ["a", "b", "c", "d", "e"];
        foreach (var id in ids)
            _youtube.AddErrors[id] = YouTubeError.Unavailable;

        var job = await CreateAsync([.. ids]);

        Assert.Equal(("incomplete", "youtube_unavailable"), (job.Status, job.Error));
        Assert.Equal(3, _youtube.AddCalls.Count);
        Assert.Equal(["failed", "failed", "failed", "pending", "pending"], job.Items.Select(i => i.Status));
    }

    [Fact]
    public async Task Expired_permission_asks_to_reconnect()
    {
        _youtube.AddErrors["a"] = YouTubeError.ReconnectRequired;

        var job = await CreateAsync(["a"]);

        Assert.Equal("reconnect_required", job.Error);
        Assert.True((await _browser.GetFromJsonAsync<MeResponse>("/api/me"))!.NeedsReconnect);
    }

    [Fact]
    public async Task Double_tap_creates_only_one_playlist()
    {
        _youtube.BlockAdds = new TaskCompletionSource();
        var first = await PostAsync(["a"]);
        var second = await PostAsync(["a"]);
        _youtube.BlockAdds.SetResult();

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        await WaitAsync((await first.Content.ReadFromJsonAsync<JobResponse>())!.Id);
        Assert.Single(_youtube.Playlists);
    }

    [Fact]
    public async Task Job_interrupted_by_a_restart_can_continue()
    {
        _youtube.Playlists["PL-half"] = new("BunnyList", "a");
        var id = await _factory.QueryDbAsync(async db =>
        {
            var job = new PlaylistJob
            {
                UserId = (await db.Users.SingleAsync()).Id, Name = "BunnyList", Privacy = "private",
                CreatedAt = DateTime.UtcNow, YouTubePlaylistId = "PL-half", Status = JobStatus.Running,
                Items =
                [
                    new() { Position = 0, VideoId = "a", Title = "a" },
                    new() { Position = 1, VideoId = "b", Title = "b" },
                ],
            };
            db.PlaylistJobs.Add(job);
            await db.SaveChangesAsync();
            return job.Id;
        });

        Assert.Equal("incomplete", (await GetAsync(id)).Status);
        await RetryAsync(id);

        Assert.Equal(["a", "b"], _youtube.Playlists["PL-half"].VideoIds);
    }

    [Fact]
    public async Task Other_users_cannot_see_the_job()
    {
        var job = await CreateAsync(["a"]);
        _factory.Email = "friend@example.com";
        _factory.GoogleId = "google-2";
        var friend = _factory.CreateBrowser();
        await ApiFactory.LoginAsync(friend);

        Assert.Equal(HttpStatusCode.NotFound, (await friend.GetAsync($"/api/playlists/jobs/{job.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await friend.PostAsync($"/api/playlists/jobs/{job.Id}/retry", null)).StatusCode);
    }

    [Theory]
    [InlineData(" ", "private")]
    [InlineData("<b>", "private")]
    [InlineData("BunnyList", "secret")]
    public async Task Rejects_invalid_data(string name, string privacy)
    {
        var response = await _browser.PostAsJsonAsync("/api/playlists", new CreateRequest(name, privacy, ["a"], null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_youtube.Playlists);
    }

    private Task<HttpResponseMessage> PostAsync(List<string> videoIds, string? replace = null) =>
        _browser.PostAsJsonAsync("/api/playlists", new CreateRequest("BunnyList", "private", videoIds, replace));

    private async Task<JobResponse> CreateAsync(List<string> videoIds, string? replace = null)
    {
        var response = await PostAsync(videoIds, replace);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await WaitAsync((await response.Content.ReadFromJsonAsync<JobResponse>())!.Id);
    }

    private async Task<JobResponse> RetryAsync(int id)
    {
        await _browser.PostAsync($"/api/playlists/jobs/{id}/retry", null);
        return await WaitAsync(id);
    }

    private async Task<JobResponse> GetAsync(int id) =>
        (await _browser.GetFromJsonAsync<JobResponse>($"/api/playlists/jobs/{id}"))!;

    private async Task<JobResponse> WaitAsync(int id)
    {
        for (var i = 0; i < 100; i++)
        {
            var job = await GetAsync(id);
            if (job.Status != "running")
                return job;
            await Task.Delay(50);
        }
        throw new TimeoutException("The job did not end");
    }
}
