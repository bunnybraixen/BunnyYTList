namespace BunnyYTList.Api.Data;

public class Channel
{
    public required string Id { get; set; } // YouTube's own id
    public required string Title { get; set; }
    public string? ThumbnailUrl { get; set; }

    // The special playlist where YouTube puts every upload. Null if the channel no longer exists.
    public string? UploadsPlaylistId { get; set; }

    // Last time YouTube confirmed this data. It cannot be kept for more than 30 days without refreshing it.
    public DateTime RefreshedAt { get; set; }
}

// Which user follows which channel. Channels and videos are shared between users.
public class Subscription
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public required string ChannelId { get; set; }
    public Channel Channel { get; set; } = null!;
}
