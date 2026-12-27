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

    // --- Playlists ---

    public class Playlist(string title, params string[] videoIds)
    {
        public string Title { get; } = title;
        public string Privacy { get; set; } = "private";
        public List<string> VideoIds { get; } = [.. videoIds];
    }

    public Dictionary<string, Playlist> Playlists { get; } = [];
    public Dictionary<string, YouTubeError> AddErrors { get; } = []; // by video id
    public HashSet<string> LostAnswers { get; } = []; // YouTube adds the video, but we get an error
    public YouTubeError? DeleteError { get; set; }
    public List<string> AddCalls { get; } = [];
    public TaskCompletionSource? BlockAdds { get; set; } // keeps a job running until the test releases it

    public Task<List<YouTubePlaylist>> GetPlaylistsAsync(string refreshToken, CancellationToken ct)
    {
        ThrowIf(Error);
        return Task.FromResult(Playlists.Select(p => new YouTubePlaylist(p.Key, p.Value.Title, p.Value.VideoIds.Count)).ToList());
    }

    public Task<HashSet<string>> GetPlaylistVideoIdsAsync(string refreshToken, string playlistId, CancellationToken ct) =>
        Task.FromResult(Find(playlistId).VideoIds.ToHashSet());

    public Task<string> CreatePlaylistAsync(string refreshToken, string name, string privacy, CancellationToken ct)
    {
        ThrowIf(Error);
        var id = $"PL-new-{Playlists.Count}";
        Playlists[id] = new Playlist(name) { Privacy = privacy };
        return Task.FromResult(id);
    }

    public async Task AddToPlaylistAsync(string refreshToken, string playlistId, string videoId, CancellationToken ct)
    {
        if (BlockAdds is not null)
            await BlockAdds.Task;
        AddCalls.Add(videoId);
        ThrowIf(AddErrors.TryGetValue(videoId, out var error) ? error : null);
        Find(playlistId).VideoIds.Add(videoId);
        ThrowIf(LostAnswers.Remove(videoId) ? YouTubeError.Unavailable : null);
    }

    public Task DeletePlaylistAsync(string refreshToken, string playlistId, CancellationToken ct)
    {
        ThrowIf(DeleteError);
        Find(playlistId);
        Playlists.Remove(playlistId);
        return Task.CompletedTask;
    }

    private Playlist Find(string id) =>
        Playlists.GetValueOrDefault(id) ?? throw new YouTubeException(YouTubeError.PlaylistNotFound);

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
