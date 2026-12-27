using System.Security.Claims;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;

namespace BunnyYTList.Api.YouTube;

public static class SubscriptionEndpoints
{
    public static void MapSubscriptionEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/subscriptions", async (
            ClaimsPrincipal principal, AppDbContext db, TokenProtector protector, IYouTubeClient youtube, CancellationToken ct) =>
        {
            var user = await db.FindUserAsync(principal, ct);
            if (user is null)
                return Results.Unauthorized();
            if (user.NeedsReconnect)
                throw new YouTubeException(YouTubeError.ReconnectRequired);

            try
            {
                var refreshToken = protector.Decrypt(user.EncryptedRefreshToken);
                return Results.Ok(await youtube.GetSubscriptionsAsync(refreshToken, ct));
            }
            catch (YouTubeException e) when (e.Error == YouTubeError.ReconnectRequired)
            {
                user.NeedsReconnect = true;
                await db.SaveChangesAsync(ct);
                throw;
            }
        }).RequireAuthorization();
    }
}
