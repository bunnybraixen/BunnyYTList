namespace BunnyYTList.Api.Data;

public class Video
{
    public required string Id { get; set; } // YouTube's own id
    public required string ChannelId { get; set; }
    public Channel Channel { get; set; } = null!;

    public required string Title { get; set; }
    public int? DurationSeconds { get; set; } // null while it is a live stream or a premiere
    public string? ThumbnailUrl { get; set; }
    public DateTime PublishedAt { get; set; } // UTC
    public DateTime FetchedAt { get; set; }   // UTC
}
