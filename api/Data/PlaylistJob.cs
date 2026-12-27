using BunnyYTList.Api.YouTube;

namespace BunnyYTList.Api.Data;

public enum JobStatus { Running, Completed, Incomplete }

public enum JobItemStatus { Pending, Added, Failed }

// One request to create a playlist. It is saved step by step, so it can continue after an error or a restart.
public class PlaylistJob
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public required string Name { get; set; }
    public required string Privacy { get; set; }
    public DateTime CreatedAt { get; set; } // UTC

    public string? YouTubePlaylistId { get; set; }  // null until YouTube creates it
    public string? ReplacesPlaylistId { get; set; } // old playlist to delete at the end; null when there is nothing left to delete

    public JobStatus Status { get; set; }
    public YouTubeError? Error { get; set; } // why it stopped
    public List<PlaylistJobItem> Items { get; set; } = [];

    // A deleted or private video will never work, so there is no point in trying again.
    public IEnumerable<PlaylistJobItem> RemainingItems => Items
        .Where(i => i.Status != JobItemStatus.Added && i.Error != YouTubeError.VideoUnavailable)
        .OrderBy(i => i.Position);
}

public class PlaylistJobItem
{
    public int JobId { get; set; }
    public int Position { get; set; }
    public required string VideoId { get; set; }
    public required string Title { get; set; }
    public JobItemStatus Status { get; set; }
    public YouTubeError? Error { get; set; }
}
