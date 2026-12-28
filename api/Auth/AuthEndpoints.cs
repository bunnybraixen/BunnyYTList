using System.Security.Claims;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.Sync;
using BunnyYTList.Api.YouTube;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Auth;

public record MeResponse(string Email, bool NeedsReconnect);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/auth/login", () =>
        {
            var properties = new GoogleChallengeProperties
            {
                RedirectUri = "/",
                IsPersistent = true, // keep the session after closing the browser
                // select_account: always lets the user choose, because the phone's default account may be another one.
                // consent: without it Google sends the refresh token only the first time.
                Prompt = "select_account consent",
            };
            return Results.Challenge(properties, [GoogleDefaults.AuthenticationScheme]);
        });

        api.MapPost("/auth/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        });

        // Revokes the Google permission and deletes everything stored about the user.
        api.MapDelete("/auth/connection", async (
            HttpContext http, AppDbContext db, TokenProtector protector, IYouTubeClient youtube,
            TimeProvider clock, CancellationToken ct) =>
        {
            var user = await db.FindUserAsync(http.User, ct);
            if (user is not null)
            {
                try
                {
                    await youtube.RevokeAsync(protector.Decrypt(user.EncryptedRefreshToken), ct);
                }
                catch (YouTubeException e) when (e.Error == YouTubeError.ReconnectRequired)
                {
                    // The token cannot be read any more. The data is deleted anyway.
                }

                db.Users.Remove(user);
                await db.SaveChangesAsync(ct);
                await SyncService.DeleteExpiredDataAsync(db, clock.GetUtcNow().UtcDateTime, ct);
            }

            await http.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        api.MapGet("/me", async (ClaimsPrincipal principal, AppDbContext db, CancellationToken ct) =>
        {
            var user = await db.FindUserAsync(principal, ct);
            return user is null
                ? Results.Unauthorized()
                : Results.Ok(new MeResponse(user.Email, user.NeedsReconnect));
        }).RequireAuthorization();
    }

    public static Task<User?> FindUserAsync(this AppDbContext db, ClaimsPrincipal principal, CancellationToken ct)
    {
        var googleId = principal.GetGoogleId();
        return db.Users.SingleOrDefaultAsync(u => u.GoogleId == googleId, ct);
    }
}
