using BunnyYTList.Api.YouTube;

namespace BunnyYTList.Api.Data;

public class User
{
    public int Id { get; set; }
    public required string GoogleId { get; set; }
    public required string Email { get; set; }

    // Encrypted with TokenProtector. Never send it to the browser.
    public required string EncryptedRefreshToken { get; set; }

    // True when Google rejected the refresh token (expired or revoked).
    public bool NeedsReconnect { get; set; }

    public DateTime? LastSyncedAt { get; set; } // UTC, last successful sync
    public YouTubeError? LastSyncError { get; set; } // null if the last sync went well
}
