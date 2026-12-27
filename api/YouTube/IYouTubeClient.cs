namespace BunnyYTList.Api.YouTube;

public record YouTubeChannel(string Id, string Title, string? ThumbnailUrl);

public record YouTubeUpload(string VideoId, DateTime PublishedAt);

public record YouTubeVideo(string Id, string Title, int? DurationSeconds, string? ThumbnailUrl);

public record YouTubePlaylist(string Id, string Title, int VideoCount);

// The only door to Google. Tests replace it with a fake.
public interface IYouTubeClient
{
    Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct);

    // Channel id -> uploads playlist id. Deleted channels are missing from the result.
    Task<Dictionary<string, string>> GetUploadsPlaylistsAsync(
        string refreshToken, IReadOnlyCollection<string> channelIds, CancellationToken ct);

    // Uploads published after "since". Stops reading pages when it finds a known video.
    Task<List<YouTubeUpload>> GetUploadsAsync(
        string refreshToken, string playlistId, DateTime since, IReadOnlySet<string> knownVideoIds, CancellationToken ct);

    // Private and deleted videos are missing from the result.
    Task<List<YouTubeVideo>> GetVideosAsync(
        string refreshToken, IReadOnlyCollection<string> videoIds, CancellationToken ct);

    Task<List<YouTubePlaylist>> GetPlaylistsAsync(string refreshToken, CancellationToken ct);

    Task<HashSet<string>> GetPlaylistVideoIdsAsync(string refreshToken, string playlistId, CancellationToken ct);

    // Returns the id of the new playlist.
    Task<string> CreatePlaylistAsync(string refreshToken, string name, string privacy, CancellationToken ct);

    Task AddToPlaylistAsync(string refreshToken, string playlistId, string videoId, CancellationToken ct);

    Task DeletePlaylistAsync(string refreshToken, string playlistId, CancellationToken ct);

    Task RevokeAsync(string refreshToken, CancellationToken ct);
}
