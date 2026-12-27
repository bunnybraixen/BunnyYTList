using System.Security.Claims;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Sync;

public record SyncStatus(bool IsRunning, DateTime? LastSyncedAt, string? Error, int QuotaUsed, int QuotaLimit);

public static class SyncEndpoints
{
    public static void MapSyncEndpoints(this RouteGroupBuilder api)
    {
        // Answers immediately. The frontend asks GET /sync until it ends.
        api.MapPost("/sync", async (
            ClaimsPrincipal principal, AppDbContext db, SyncWorker worker, TimeProvider clock,
            CancellationToken ct, bool onlyIfStale = false) =>
        {
            var user = await db.FindUserAsync(principal, ct);
            if (user is null)
                return Results.Unauthorized();
            if (user.NeedsReconnect)
                throw new YouTubeException(YouTubeError.ReconnectRequired);

            var isFresh = user.LastSyncedAt > clock.GetUtcNow().UtcDateTime - SyncWorker.StaleAfter;
            if (!(onlyIfStale && isFresh))
                worker.Enqueue(user.Id);

            return Results.Accepted();
        }).RequireAuthorization();

        api.MapGet("/sync", async (
            ClaimsPrincipal principal, AppDbContext db, SyncWorker worker, TimeProvider clock, CancellationToken ct) =>
        {
            // Read this before the database: if it says "finished", the result is already saved.
            var googleId = principal.GetGoogleId();
            var userId = await db.Users.Where(u => u.GoogleId == googleId).Select(u => (int?)u.Id).SingleOrDefaultAsync(ct);
            if (userId is null)
                return Results.Unauthorized();
            var isRunning = worker.IsPending(userId.Value);

            var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
            var today = QuotaTracker.Today(clock);
            var quotaUsed = await db.QuotaUsage.Where(q => q.Day == today).Select(q => q.Units).SingleOrDefaultAsync(ct);

            return Results.Ok(new SyncStatus(
                isRunning, user.LastSyncedAt, user.LastSyncError?.ToCode(), quotaUsed, QuotaTracker.DailyLimit));
        }).RequireAuthorization();
    }
}
