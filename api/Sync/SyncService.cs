using System.Collections.Concurrent;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.YouTube;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Sync;

public class SyncService(
    AppDbContext db, IYouTubeClient youtube, TokenProtector protector, TimeProvider clock, ILogger<SyncService> logger)
{
    public static readonly TimeSpan VideoWindow = TimeSpan.FromDays(21);

    // YouTube's policies allow 30 days without refreshing the data. We leave one day of margin.
    private static readonly TimeSpan MaxDataAge = TimeSpan.FromDays(29);

    // Saved videos are checked again once a day, to notice new titles and deleted videos.
    private static readonly TimeSpan VideoRefreshAge = TimeSpan.FromDays(1);

    public async Task SyncAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([userId], ct);
        if (user is null || user.NeedsReconnect)
            return;

        try
        {
            var refreshToken = protector.Decrypt(user.EncryptedRefreshToken);
            var now = clock.GetUtcNow().UtcDateTime;

            var channels = await SyncSubscriptionsAsync(user.Id, refreshToken, now, ct);
            await SyncVideosAsync(channels, refreshToken, now, ct);
            await DeleteExpiredDataAsync(db, now, ct);

            user.LastSyncedAt = now;
            user.LastSyncError = null;
        }
        catch (YouTubeException e)
        {
            logger.LogWarning("Sync of user {UserId} stopped: {Error}", userId, e.Error);
            user.LastSyncError = e.Error;
            user.NeedsReconnect = e.Error == YouTubeError.ReconnectRequired;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<List<Channel>> SyncSubscriptionsAsync(
        int userId, string refreshToken, DateTime now, CancellationToken ct)
    {
        var subscribed = await youtube.GetSubscriptionsAsync(refreshToken, ct);
        var ids = subscribed.Select(c => c.Id).ToList();
        var uploads = await youtube.GetUploadsPlaylistsAsync(refreshToken, ids, ct);

        var channels = await db.Channels.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        foreach (var item in subscribed)
        {
            if (!channels.TryGetValue(item.Id, out var channel))
            {
                channel = new Channel { Id = item.Id, Title = item.Title };
                channels[item.Id] = channel;
                db.Channels.Add(channel);
            }

            channel.Title = item.Title;
            channel.ThumbnailUrl = item.ThumbnailUrl;
            channel.UploadsPlaylistId = uploads.GetValueOrDefault(item.Id);
            channel.RefreshedAt = now;
        }

        var current = await db.Subscriptions.Where(s => s.UserId == userId).ToListAsync(ct);
        db.Subscriptions.RemoveRange(current.Where(s => !channels.ContainsKey(s.ChannelId)));
        var newIds = ids.Except(current.Select(s => s.ChannelId));
        db.Subscriptions.AddRange(newIds.Select(id => new Subscription { UserId = userId, ChannelId = id }));

        await db.SaveChangesAsync(ct);
        return channels.Values.ToList();
    }

    private async Task SyncVideosAsync(List<Channel> channels, string refreshToken, DateTime now, CancellationToken ct)
    {
        var channelIds = channels.Select(c => c.Id).ToList();
        var saved = await db.Videos.Where(v => channelIds.Contains(v.ChannelId)).ToDictionaryAsync(v => v.Id, ct);

        var found = await FindUploadsAsync(channels, refreshToken, now - VideoWindow, saved.Keys.ToHashSet(), ct);

        var newIds = found.Keys.Where(id => !saved.ContainsKey(id));
        var idsToRefresh = saved.Values
            .Where(v => v.DurationSeconds is null || v.FetchedAt < now - VideoRefreshAge)
            .Select(v => v.Id);
        var idsToFetch = newIds.Concat(idsToRefresh).ToList();

        // Nothing is saved before this call ends. If it fails, the next sync finds the same new videos again.
        var details = (await youtube.GetVideosAsync(refreshToken, idsToFetch, ct)).ToDictionary(v => v.Id);

        foreach (var id in idsToFetch)
        {
            var video = saved.GetValueOrDefault(id);

            if (!details.TryGetValue(id, out var data))
            {
                if (video is not null)
                    db.Videos.Remove(video); // it was deleted or made private
                continue;
            }

            if (video is null)
            {
                var (channelId, publishedAt) = found[id];
                video = new Video { Id = id, ChannelId = channelId, Title = data.Title, PublishedAt = publishedAt };
                db.Videos.Add(video);
            }

            video.Title = data.Title;
            video.DurationSeconds = data.DurationSeconds;
            video.ThumbnailUrl = data.ThumbnailUrl;
            video.FetchedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    // Asks for the uploads of several channels at the same time, because there can be hundreds.
    private async Task<ConcurrentDictionary<string, (string ChannelId, DateTime PublishedAt)>> FindUploadsAsync(
        List<Channel> channels, string refreshToken, DateTime since, HashSet<string> knownVideoIds, CancellationToken ct)
    {
        var found = new ConcurrentDictionary<string, (string, DateTime)>();
        var withUploads = channels.Where(c => c.UploadsPlaylistId is not null).ToList();
        var failures = 0;

        var options = new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct };
        await Parallel.ForEachAsync(withUploads, options, async (channel, token) =>
        {
            try
            {
                var uploads = await youtube.GetUploadsAsync(
                    refreshToken, channel.UploadsPlaylistId!, since, knownVideoIds, token);
                foreach (var upload in uploads)
                    found[upload.VideoId] = (channel.Id, upload.PublishedAt);
            }
            catch (YouTubeException e) when (e.Error == YouTubeError.Unavailable)
            {
                // One broken channel must not stop the others. The next sync tries again.
                logger.LogWarning("Could not read the uploads of channel {ChannelId}", channel.Id);
                Interlocked.Increment(ref failures);
            }
        });

        if (failures > 0 && failures == withUploads.Count)
            throw new YouTubeException(YouTubeError.Unavailable);

        return found;
    }

    public static async Task DeleteExpiredDataAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        await db.Videos.Where(v => v.PublishedAt < now - VideoWindow).ExecuteDeleteAsync(ct);
        await db.PlaylistJobs.Where(j => j.CreatedAt < now - MaxDataAge).ExecuteDeleteAsync(ct);

        // Deleting a channel also deletes its videos and subscriptions (cascade).
        await db.Channels
            .Where(c => c.RefreshedAt < now - MaxDataAge || !db.Subscriptions.Any(s => s.ChannelId == c.Id))
            .ExecuteDeleteAsync(ct);
    }
}
