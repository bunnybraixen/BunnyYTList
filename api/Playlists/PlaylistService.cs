using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Playlists;

public class PlaylistService(
    AppDbContext db, IYouTubeClient youtube, TokenProtector protector, ILogger<PlaylistService> logger)
{
    // Failed calls spend quota too. After several in a row, YouTube probably has a problem.
    private const int MaxFailuresInARow = 3;

    // Runs a new job, or continues one that stopped halfway. Each step is saved before the next one.
    public async Task RunAsync(int jobId, CancellationToken ct)
    {
        var job = await db.PlaylistJobs
            .Include(j => j.User).Include(j => j.Items)
            .SingleOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null)
            return;

        try
        {
            var refreshToken = protector.Decrypt(job.User.EncryptedRefreshToken);
            await CreateOrCheckPlaylistAsync(job, refreshToken, ct);
            await AddVideosAsync(job, refreshToken, ct);

            var isComplete = !job.RemainingItems.Any();
            var hasVideos = job.Items.Any(i => i.Status == JobItemStatus.Added);

            // The old playlist is deleted only when the new one is ready.
            if (isComplete && hasVideos && job.ReplacesPlaylistId is not null)
                await DeleteOldPlaylistAsync(job, refreshToken, ct);

            job.Status = isComplete ? JobStatus.Completed : JobStatus.Incomplete;
            job.Error = null;
        }
        catch (YouTubeException e)
        {
            logger.LogWarning("Playlist job {JobId} stopped: {Error}", jobId, e.Error);
            job.Status = JobStatus.Incomplete;
            job.Error = e.Error;
            if (e.Error == YouTubeError.ReconnectRequired)
                job.User.NeedsReconnect = true;
        }

        await SaveAsync();
    }

    private async Task CreateOrCheckPlaylistAsync(PlaylistJob job, string refreshToken, CancellationToken ct)
    {
        if (job.YouTubePlaylistId is null)
        {
            job.YouTubePlaylistId = await youtube.CreatePlaylistAsync(refreshToken, job.Name, job.Privacy, ct);
        }
        else
        {
            // An earlier "add" may have worked even if its answer never arrived. Asking first avoids duplicates.
            var existing = await youtube.GetPlaylistVideoIdsAsync(refreshToken, job.YouTubePlaylistId, ct);
            foreach (var item in job.RemainingItems.Where(i => existing.Contains(i.VideoId)).ToList())
                MarkAdded(item);
        }

        await SaveAsync();
    }

    private async Task AddVideosAsync(PlaylistJob job, string refreshToken, CancellationToken ct)
    {
        var failuresInARow = 0;

        // One by one and in order: YouTube has no way to add several videos in one call.
        foreach (var item in job.RemainingItems.ToList())
        {
            try
            {
                await youtube.AddToPlaylistAsync(refreshToken, job.YouTubePlaylistId!, item.VideoId, ct);
                MarkAdded(item);
                failuresInARow = 0;
            }
            catch (YouTubeException e) when (e.Error is YouTubeError.VideoUnavailable or YouTubeError.Unavailable)
            {
                item.Status = JobItemStatus.Failed;
                item.Error = e.Error;
                failuresInARow = e.Error == YouTubeError.Unavailable ? failuresInARow + 1 : 0;
                if (failuresInARow == MaxFailuresInARow)
                    throw;
            }

            await SaveAsync();
        }
    }

    private async Task DeleteOldPlaylistAsync(PlaylistJob job, string refreshToken, CancellationToken ct)
    {
        try
        {
            await youtube.DeletePlaylistAsync(refreshToken, job.ReplacesPlaylistId!, ct);
        }
        catch (YouTubeException e) when (e.Error == YouTubeError.PlaylistNotFound)
        {
            // The user already deleted it.
        }

        job.ReplacesPlaylistId = null;
    }

    private static void MarkAdded(PlaylistJobItem item)
    {
        item.Status = JobItemStatus.Added;
        item.Error = null;
    }

    // Without cancellation: what already happened in YouTube must be saved even if the server is stopping.
    private Task SaveAsync() => db.SaveChangesAsync(CancellationToken.None);
}
