using System.Net;
using System.Net.Http.Json;
using BunnyYTList.Api.Videos;

namespace BunnyYTList.Api.Tests;

public class VideoTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _browser;
    private readonly FakeYouTubeClient _youtube;
    private readonly DateTime _now = DateTime.UtcNow;

    public VideoTests()
    {
        _browser = _factory.CreateBrowser();
        _youtube = _factory.YouTube;
        _youtube.AddChannel("UC1", "Cocina fácil");
        _youtube.AddChannel("UC2", "Noticias");
    }

    public Task InitializeAsync() => ApiFactory.LoginAsync(_browser);
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Requires_login()
    {
        var response = await _factory.CreateBrowser().GetAsync("/api/videos");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Returns_the_newest_first()
    {
        _youtube.AddVideo("a", "UC1", _now.AddHours(-3), "Pan", 125);
        _youtube.AddVideo("b", "UC2", _now.AddHours(-1));
        await _factory.SyncAsync();

        var page = await GetAsync("");

        Assert.Equal(["b", "a"], page.Items.Select(v => v.Id));
        Assert.Equal(2, page.Total);
        Assert.Null(page.NextCursor);
        var pan = page.Items[1];
        Assert.Equal(("Pan", "UC1", "Cocina fácil", 125), (pan.Title, pan.ChannelId, pan.ChannelTitle, pan.DurationSeconds!.Value));
        Assert.Equal(DateTimeKind.Utc, pan.PublishedAt.Kind);
    }

    [Theory]
    [InlineData("channelId=UC2", "news")]
    [InlineData("q=PAN", "bread")]
    [InlineData("q=noticias", "news")]         // also searches the channel name
    [InlineData("q=100%25", "percent")]        // "%" is a plain character, not a wildcard
    [InlineData("minSeconds=181", "live,percent,news")] // hides "bread", keeps the live stream
    [InlineData("q=pan&channelId=UC2", "")]
    public async Task Filters(string query, string expected)
    {
        _youtube.AddVideo("news", "UC2", _now.AddHours(-4), "Resumen");
        _youtube.AddVideo("percent", "UC1", _now.AddHours(-3), "100% cacao");
        _youtube.AddVideo("bread", "UC1", _now.AddHours(-2), "Pan casero", 180);
        _youtube.AddVideo("live", "UC1", _now.AddHours(-1), "En vivo", null);
        await _factory.SyncAsync();

        var page = await GetAsync(query);

        Assert.Equal(expected, string.Join(",", page.Items.Select(v => v.Id)));
    }

    [Fact]
    public async Task Date_filter_uses_whole_days_in_Chile()
    {
        var day = DateOnly.FromDateTime(_now.AddDays(-5));
        var start = LocalDates.StartOfDayUtc(day);
        var end = LocalDates.StartOfDayUtc(day.AddDays(1));
        _youtube.AddVideo("before", "UC1", start.AddSeconds(-1));
        _youtube.AddVideo("first", "UC1", start);
        _youtube.AddVideo("last", "UC1", end.AddSeconds(-1));
        _youtube.AddVideo("after", "UC1", end);
        await _factory.SyncAsync();

        var page = await GetAsync($"from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}");

        Assert.Equal(["last", "first"], page.Items.Select(v => v.Id));
    }

    [Theory]
    [InlineData("2026-07-15", "2026-07-15T04:00:00Z")] // winter: UTC-4
    [InlineData("2026-12-15", "2026-12-15T03:00:00Z")] // summer: UTC-3
    [InlineData("2026-09-06", "2026-09-06T04:00:00Z")] // clocks change and this midnight does not exist
    public void Start_of_day_in_Chile(string day, string expectedUtc)
    {
        Assert.Equal(DateTime.Parse(expectedUtc).ToUniversalTime(), LocalDates.StartOfDayUtc(DateOnly.Parse(day)));
    }

    [Fact]
    public async Task Pages_do_not_repeat_or_skip_videos()
    {
        // Several videos share the same second, to test the tie-break too.
        for (var i = 0; i < 230; i++)
            _youtube.AddVideo($"v_{i:000}", "UC1", _now.AddMinutes(-(i / 7) - 1));
        await _factory.SyncAsync();

        var first = await GetAsync("");
        _youtube.AddVideo("newer", "UC1", _now); // arrives while the user is reading
        await _factory.SyncAsync();
        var second = await GetAsync($"cursor={first.NextCursor}");
        var third = await GetAsync($"cursor={second.NextCursor}");

        var ids = first.Items.Concat(second.Items).Concat(third.Items).Select(v => v.Id).ToList();
        Assert.Equal([100, 100, 30], [first.Items.Count, second.Items.Count, third.Items.Count]);
        Assert.Equal(230, ids.Distinct().Count());
        Assert.DoesNotContain("newer", ids);
        Assert.Null(third.NextCursor);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("-5_abc")]
    public async Task Invalid_cursor_is_rejected(string cursor)
    {
        var response = await _browser.GetAsync($"/api/videos?cursor={cursor}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Each_user_only_sees_their_own_channels()
    {
        _youtube.AddVideo("a", "UC1", _now.AddHours(-1));
        await _factory.SyncAsync();

        _factory.Email = "friend@example.com";
        _factory.GoogleId = "google-2";
        var friend = _factory.CreateBrowser();
        await ApiFactory.LoginAsync(friend);

        Assert.Empty((await friend.GetFromJsonAsync<VideoPage>("/api/videos"))!.Items);
        Assert.Empty((await friend.GetFromJsonAsync<List<ChannelItem>>("/api/subscriptions"))!);
    }

    [Fact]
    public async Task Subscriptions_include_the_number_of_videos()
    {
        _youtube.AddVideo("a", "UC1", _now.AddHours(-1));
        await _factory.SyncAsync();

        var channels = await _browser.GetFromJsonAsync<List<ChannelItem>>("/api/subscriptions");

        Assert.Equal([("UC1", 1), ("UC2", 0)], channels!.Select(c => (c.Id, c.VideoCount)));
    }

    private async Task<VideoPage> GetAsync(string query) =>
        (await _browser.GetFromJsonAsync<VideoPage>($"/api/videos?{query}"))!;
}
