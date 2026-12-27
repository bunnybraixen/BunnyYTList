using System.Security.Claims;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Videos;

public record ChannelItem(string Id, string Title, string? ThumbnailUrl, int VideoCount);

public record VideoItem(
    string Id, string Title, string ChannelId, string ChannelTitle,
    int? DurationSeconds, DateTime PublishedAt, string? ThumbnailUrl);

public record VideoPage(List<VideoItem> Items, int Total, string? NextCursor);

public static class VideoEndpoints
{
    private const int PageSize = 100;

    public static void MapVideoEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/subscriptions", async (ClaimsPrincipal principal, AppDbContext db, CancellationToken ct) =>
        {
            var googleId = principal.GetGoogleId();
            return await db.Subscriptions
                .Where(s => s.User.GoogleId == googleId)
                .OrderBy(s => s.Channel.Title)
                .Select(s => new ChannelItem(
                    s.ChannelId, s.Channel.Title, s.Channel.ThumbnailUrl,
                    db.Videos.Count(v => v.ChannelId == s.ChannelId)))
                .ToListAsync(ct);
        }).RequireAuthorization();

        // "from" and "to" are days in Chile, both included.
        api.MapGet("/videos", async (
            ClaimsPrincipal principal, AppDbContext db, CancellationToken ct,
            DateOnly? from, DateOnly? to, string? channelId, string? q, int? minSeconds, string? cursor) =>
        {
            if (!TryParseCursor(cursor, out var after))
                return Results.BadRequest(new { code = "invalid_cursor" });

            // Nothing reaches the database until CountAsync/ToListAsync: each Where only builds the SQL.
            var googleId = principal.GetGoogleId();
            var videos = db.Videos.Where(v =>
                db.Subscriptions.Any(s => s.User.GoogleId == googleId && s.ChannelId == v.ChannelId));

            if (from is not null)
            {
                var start = LocalDates.StartOfDayUtc(from.Value);
                videos = videos.Where(v => v.PublishedAt >= start);
            }
            if (to is not null)
            {
                var end = LocalDates.StartOfDayUtc(to.Value.AddDays(1));
                videos = videos.Where(v => v.PublishedAt < end);
            }
            if (!string.IsNullOrEmpty(channelId))
                videos = videos.Where(v => v.ChannelId == channelId);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var pattern = $"%{EscapeLike(q.Trim())}%";
                videos = videos.Where(v =>
                    EF.Functions.ILike(v.Title, pattern, "\\") || EF.Functions.ILike(v.Channel.Title, pattern, "\\"));
            }
            // Live streams have no duration yet, but they are not short videos.
            if (minSeconds is not null)
                videos = videos.Where(v => v.DurationSeconds == null || v.DurationSeconds >= minSeconds);

            var total = await videos.CountAsync(ct);

            // The cursor points at the last video already shown, so new videos do not move the pages.
            if (after is var (publishedAt, id))
                videos = videos.Where(v =>
                    v.PublishedAt < publishedAt || (v.PublishedAt == publishedAt && string.Compare(v.Id, id) < 0));

            var items = await videos
                .OrderByDescending(v => v.PublishedAt).ThenByDescending(v => v.Id)
                .Take(PageSize + 1) // one extra, only to know if there is another page
                .Select(v => new VideoItem(
                    v.Id, v.Title, v.ChannelId, v.Channel.Title, v.DurationSeconds, v.PublishedAt, v.ThumbnailUrl))
                .ToListAsync(ct);

            string? nextCursor = null;
            if (items.Count > PageSize)
            {
                items.RemoveAt(PageSize);
                nextCursor = $"{items[^1].PublishedAt.Ticks}_{items[^1].Id}";
            }

            return Results.Ok(new VideoPage(items, total, nextCursor));
        }).RequireAuthorization();
    }

    // "%" and "_" are wildcards in LIKE: here the user means the plain characters.
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static bool TryParseCursor(string? cursor, out (DateTime PublishedAt, string Id)? after)
    {
        after = null;
        if (string.IsNullOrEmpty(cursor))
            return true;

        // Video ids can contain "_", so split only at the first one.
        var parts = cursor.Split('_', 2);
        if (parts.Length != 2 || !long.TryParse(parts[0], out var ticks)
            || ticks < 0 || ticks > DateTime.MaxValue.Ticks)
            return false;

        after = (new DateTime(ticks, DateTimeKind.Utc), parts[1]);
        return true;
    }
}
