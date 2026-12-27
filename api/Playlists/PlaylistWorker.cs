namespace BunnyYTList.Api.Playlists;

// Creates one playlist at a time. The ids of its queue are job ids.
public class PlaylistWorker(IServiceScopeFactory scopes, ILogger<PlaylistWorker> logger) : QueueWorker(scopes, logger)
{
    protected override Task ProcessAsync(int jobId, IServiceProvider services, CancellationToken ct) =>
        services.GetRequiredService<PlaylistService>().RunAsync(jobId, ct);
}
