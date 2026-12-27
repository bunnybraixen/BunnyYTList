namespace BunnyYTList.Api.YouTube;

public record YouTubeChannel(string Id, string Title, string? ThumbnailUrl);

// The only door to Google. Tests replace it with a fake.
public interface IYouTubeClient
{
    Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct);

    Task RevokeAsync(string refreshToken, CancellationToken ct);
}
