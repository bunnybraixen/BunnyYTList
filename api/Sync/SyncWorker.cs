using BunnyYTList.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Sync;

// Syncs one user at a time. The ids of its queue are user ids.
public class SyncWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SyncWorker> logger)
    : QueueWorker(scopes, logger)
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(6);

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    protected override Task ExecuteAsync(CancellationToken ct) =>
        Task.WhenAll(EnqueueStaleUsersAsync(ct), base.ExecuteAsync(ct));

    protected override Task ProcessAsync(int userId, IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<SyncService>().SyncAsync(userId, ct);

    private async Task EnqueueStaleUsersAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(CheckInterval);
        do
        {
            await RunSafelyAsync(async services =>
            {
                var db = services.GetRequiredService<AppDbContext>();
                var now = clock.GetUtcNow().UtcDateTime;
                await SyncService.DeleteExpiredDataAsync(db, now, ct);

                var staleUsers = await db.Users
                    .Where(u => !u.NeedsReconnect && (u.LastSyncedAt == null || u.LastSyncedAt < now - StaleAfter))
                    .Select(u => u.Id)
                    .ToListAsync(ct);
                staleUsers.ForEach(Enqueue);
            });
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
