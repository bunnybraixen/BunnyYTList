using System.Security.Claims;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Playlists;

public record PreviewRequest(string Name, int VideoCount);

// Cost does not include deleting an old playlist, which is ReplaceCost more.
public record PreviewResponse(int Cost, int ReplaceCost, int QuotaUsed, int QuotaLimit, List<YouTubePlaylist> SameName);

public record CreateRequest(string Name, string Privacy, List<string> VideoIds, string? ReplacePlaylistId);

public record JobItemResponse(string VideoId, string Title, string Status, string? Error);

public record JobResponse(
    int Id, string Name, string Status, string? Error, string? PlaylistId, bool OldPlaylistPending,
    int RetryCost, List<JobItemResponse> Items);

public static class PlaylistEndpoints
{
    private const int MaxNameLength = 150; // YouTube's limit
    private const int MaxVideos = 200;     // about one day of quota

    public static void MapPlaylistEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/playlists").RequireAuthorization();

        // What the user sees before confirming: cost and playlists with the same name.
        group.MapPost("/preview", async (
            PreviewRequest request, ClaimsPrincipal principal, AppDbContext db, TokenProtector protector,
            IYouTubeClient youtube, TimeProvider clock, CancellationToken ct) =>
        {
            if (!IsValidName(request.Name))
                return BadRequest("invalid_name");

            var user = await db.FindUserAsync(principal, ct);
            if (user is null)
                return Results.Unauthorized();

            var sameName = await FindSameNameAsync(user, request.Name, db, protector, youtube, ct);
            var today = QuotaTracker.Today(clock);
            var used = await db.QuotaUsage.Where(q => q.Day == today).Select(q => q.Units).SingleOrDefaultAsync(ct);

            return Results.Ok(new PreviewResponse(
                GoogleYouTubeClient.WriteCost * (1 + request.VideoCount), GoogleYouTubeClient.WriteCost,
                used, QuotaTracker.DailyLimit, sameName));
        });

        group.MapPost("/", async (
            CreateRequest request, ClaimsPrincipal principal, AppDbContext db, TokenProtector protector,
            IYouTubeClient youtube, PlaylistWorker worker, TimeProvider clock, CancellationToken ct) =>
        {
            var videoIds = (request.VideoIds ?? []).Distinct().ToList();
            if (!IsValidName(request.Name))
                return BadRequest("invalid_name");
            if (request.Privacy is not ("private" or "unlisted" or "public"))
                return BadRequest("invalid_privacy");
            if (videoIds.Count is 0 or > MaxVideos)
                return BadRequest("invalid_video_count");

            var user = await db.FindUserAsync(principal, ct);
            if (user is null)
                return Results.Unauthorized();

            // Avoids two playlists after a double tap.
            var runningJobs = await db.PlaylistJobs
                .Where(j => j.UserId == user.Id && j.Status == JobStatus.Running).Select(j => j.Id).ToListAsync(ct);
            if (runningJobs.Any(worker.IsPending))
                return Results.Conflict(new { code = "already_running" });

            // Never delete a playlist only because the browser says so: it must be the user's and have this name.
            if (request.ReplacePlaylistId is not null)
            {
                var sameName = await FindSameNameAsync(user, request.Name, db, protector, youtube, ct);
                if (sameName.All(p => p.Id != request.ReplacePlaylistId))
                    return BadRequest("invalid_replacement");
            }

            var titles = await db.Videos.Where(v => videoIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Title, ct);
            var job = new PlaylistJob
            {
                UserId = user.Id,
                Name = request.Name.Trim(),
                Privacy = request.Privacy,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
                ReplacesPlaylistId = request.ReplacePlaylistId,
                Status = JobStatus.Running,
                Items = videoIds.Select((id, position) => new PlaylistJobItem
                {
                    Position = position,
                    VideoId = id,
                    Title = titles.GetValueOrDefault(id, id),
                }).ToList(),
            };
            db.PlaylistJobs.Add(job);
            await db.SaveChangesAsync(ct);

            worker.Enqueue(job.Id);
            return Results.Accepted(value: ToResponse(job, isRunning: true));
        });

        group.MapGet("/jobs/{id:int}", async (
            int id, ClaimsPrincipal principal, AppDbContext db, PlaylistWorker worker, CancellationToken ct) =>
        {
            // Read this before the database: if it says "finished", the result is already saved.
            var isRunning = worker.IsPending(id);
            var job = await FindJobAsync(id, principal, db, ct);
            return job is null ? Results.NotFound() : Results.Ok(ToResponse(job, isRunning));
        });

        group.MapPost("/jobs/{id:int}/retry", async (
            int id, ClaimsPrincipal principal, AppDbContext db, PlaylistWorker worker, CancellationToken ct) =>
        {
            var job = await FindJobAsync(id, principal, db, ct);
            if (job is null)
                return Results.NotFound();

            if (job.Status != JobStatus.Completed && !worker.IsPending(id))
            {
                job.Status = JobStatus.Running;
                job.Error = null;
                await db.SaveChangesAsync(ct);
                worker.Enqueue(id);
            }
            return Results.Accepted(value: ToResponse(job, worker.IsPending(id)));
        });
    }

    private static async Task<List<YouTubePlaylist>> FindSameNameAsync(
        User user, string name, AppDbContext db, TokenProtector protector, IYouTubeClient youtube, CancellationToken ct)
    {
        if (user.NeedsReconnect)
            throw new YouTubeException(YouTubeError.ReconnectRequired);

        try
        {
            var playlists = await youtube.GetPlaylistsAsync(protector.Decrypt(user.EncryptedRefreshToken), ct);
            return playlists.Where(p => string.Equals(p.Title.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        }
        catch (YouTubeException e) when (e.Error == YouTubeError.ReconnectRequired)
        {
            user.NeedsReconnect = true;
            await db.SaveChangesAsync(ct);
            throw;
        }
    }

    private static Task<PlaylistJob?> FindJobAsync(
        int id, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var googleId = principal.GetGoogleId();
        return db.PlaylistJobs.Include(j => j.Items)
            .SingleOrDefaultAsync(j => j.Id == id && j.User.GoogleId == googleId, ct);
    }

    private static JobResponse ToResponse(PlaylistJob job, bool isRunning)
    {
        // "Running" in the database but not in the worker means that the server restarted halfway.
        var status = isRunning ? JobStatus.Running
            : job.Status == JobStatus.Running ? JobStatus.Incomplete
            : job.Status;

        var writes = job.RemainingItems.Count()
            + (job.YouTubePlaylistId is null ? 1 : 0)
            + (job.ReplacesPlaylistId is null ? 0 : 1);

        return new JobResponse(
            job.Id, job.Name, status.ToString().ToLowerInvariant(), job.Error?.ToCode(), job.YouTubePlaylistId,
            job.ReplacesPlaylistId is not null, writes * GoogleYouTubeClient.WriteCost,
            job.Items.OrderBy(i => i.Position).Select(i => new JobItemResponse(
                i.VideoId, i.Title, i.Status.ToString().ToLowerInvariant(), i.Error?.ToCode())).ToList());
    }

    // YouTube rejects names with < or >.
    private static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= MaxNameLength && name.IndexOfAny(['<', '>']) < 0;

    private static IResult BadRequest(string code) => Results.BadRequest(new { code });
}
