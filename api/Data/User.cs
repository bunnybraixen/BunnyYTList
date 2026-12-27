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
}
