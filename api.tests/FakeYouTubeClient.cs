using System.Collections.Concurrent;
using BunnyYTList.Api.YouTube;

namespace BunnyYTList.Api.Tests;

// A small YouTube in memory. Tests change its content and then sync.
public class FakeYouTubeClient : IYouTubeClient
{
    private record Video(string ChannelId, DateTime PublishedAt, YouTubeVideo Details);

    private readonly Dictionary<string, YouTubeChannel> _channels = [];
    private readonly Dictionary<string, Video> _videos = [];

    public YouTubeError? Error { get; set; }          // every call fails
    public YouTubeError? VideoDetailsError { get; set; } // only the last step fails
    public HashSet<string> BrokenChannels { get; } = [];
    public string? LastToken { get; private set; }
    public List<string> RevokedTokens { get; } = [];
    public ConcurrentBag<string> VideoDetailsAsked { get; } = [];

    public void AddChannel(string id, string title) => _channels[id] = new YouTubeChannel(id, title, null);

    public void RemoveChannel(string id) => _channels.Remove(id);

    public void AddVideo(string id, string channelId, DateTime publishedAt, string? title = null, int? seconds = 600) =>
        _videos[id] = new Video(channelId, publishedAt, new YouTubeVideo(id, title ?? id, seconds, null));

    public void RemoveVideo(string id) => _videos.Remove(id);

    public Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct)
    {
        LastToken = refreshToken;
        ThrowIf(Error);
        return Task.FromResult(_channels.Values.ToList());
    }

    public Task<Dictionary<string, string>> GetUploadsPlaylistsAsync(
        string refreshToken, IReadOnlyCollection<string> channelIds, CancellationToken ct) =>
        Task.FromResult(channelIds.ToDictionary(id => id, id => id)); // here both ids are the same

    public Task<List<YouTubeUpload>> GetUploadsAsync(
        string refreshToken, string playlistId, DateTime since, IReadOnlySet<string> knownVideoIds, CancellationToken ct)
    {
        ThrowIf(BrokenChannels.Contains(playlistId) ? YouTubeError.Unavailable : null);
        return Task.FromResult(_videos
            .Where(v => v.Value.ChannelId == playlistId && v.Value.PublishedAt >= since)
            .Select(v => new YouTubeUpload(v.Key, v.Value.PublishedAt))
            .ToList());
    }

    public Task<List<YouTubeVideo>> GetVideosAsync(
        string refreshToken, IReadOnlyCollection<string> videoIds, CancellationToken ct)
    {
        ThrowIf(VideoDetailsError);
        foreach (var id in videoIds)
            VideoDetailsAsked.Add(id);
        return Task.FromResult(videoIds.Where(_videos.ContainsKey).Select(id => _videos[id].Details).ToList());
    }

    public Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        RevokedTokens.Add(refreshToken);
        return Task.CompletedTask;
    }

    private static void ThrowIf(YouTubeError? error)
    {
        if (error is not null)
            throw new YouTubeException(error.Value);
    }
}
