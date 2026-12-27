using System.Collections.Concurrent;
using System.Threading.Channels;
using BunnyYTList.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Sync;

// Runs in the background while the server is on. It syncs one user at a time.
public class SyncWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SyncWorker> logger) : BackgroundService
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(6);

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    // A System.Threading.Channel is an in-memory queue. Nothing to do with YouTube channels.
    private readonly Channel<int> _queue = System.Threading.Channels.Channel.CreateUnbounded<int>();
    private readonly ConcurrentDictionary<int, bool> _pendingUsers = new();

    // Asking twice for the same user while the first sync is pending does nothing.
    public void Enqueue(int userId)
    {
        if (_pendingUsers.TryAdd(userId, true))
            _queue.Writer.TryWrite(userId);
    }

    public bool IsPending(int userId) => _pendingUsers.ContainsKey(userId);

    protected override Task ExecuteAsync(CancellationToken ct) =>
        Task.WhenAll(EnqueueStaleUsersAsync(ct), ProcessQueueAsync(ct));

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

    private async Task ProcessQueueAsync(CancellationToken ct)
    {
        await foreach (var userId in _queue.Reader.ReadAllAsync(ct))
        {
            await RunSafelyAsync(services => services.GetRequiredService<SyncService>().SyncAsync(userId, ct));
            _pendingUsers.TryRemove(userId, out _);
        }
    }

    // The worker lives as long as the server, but a DbContext must be short-lived: each job gets its own scope.
    // An unexpected error is logged and does not stop the worker.
    private async Task RunSafelyAsync(Func<IServiceProvider, Task> job)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await job(scope.ServiceProvider);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Background job failed");
        }
    }
}
