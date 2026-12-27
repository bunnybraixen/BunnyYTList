using System.Collections.Concurrent;
using System.Threading.Channels;

namespace BunnyYTList.Api;

// A queue of ids processed one by one in the background while the server is on.
// The queue lives in memory: what must survive a restart is in the database.
public abstract class QueueWorker(IServiceScopeFactory scopes, ILogger logger) : BackgroundService
{
    // A System.Threading.Channel is an in-memory queue. Nothing to do with YouTube channels.
    private readonly Channel<int> _queue = Channel.CreateUnbounded<int>();
    private readonly ConcurrentDictionary<int, bool> _pending = new();

    // Asking twice for the same id while the first one is pending does nothing.
    public void Enqueue(int id)
    {
        if (_pending.TryAdd(id, true))
            _queue.Writer.TryWrite(id);
    }

    public bool IsPending(int id) => _pending.ContainsKey(id);

    protected abstract Task ProcessAsync(int id, IServiceProvider services, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var id in _queue.Reader.ReadAllAsync(ct))
        {
            await RunSafelyAsync(services => ProcessAsync(id, services, ct));
            _pending.TryRemove(id, out _);
        }
    }

    // The worker lives as long as the server, but a DbContext must be short-lived: each job gets its own scope.
    // An unexpected error is logged and does not stop the worker.
    protected async Task RunSafelyAsync(Func<IServiceProvider, Task> job)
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
