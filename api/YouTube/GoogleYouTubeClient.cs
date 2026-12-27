using System.Collections.Concurrent;
using System.Xml;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Http;
using Google.Apis.Services;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using IHttpClientFactory = Google.Apis.Http.IHttpClientFactory;

namespace BunnyYTList.Api.YouTube;

public class GoogleYouTubeClient(
    IConfiguration config, IHttpClientFactory httpClientFactory, IQuotaTracker quota,
    ILogger<GoogleYouTubeClient> logger) : IYouTubeClient
{
    public const int ReadCost = 1;
    public const int WriteCost = 50;

    private const int MaxPageSize = 50; // YouTube's limit, both for results per page and ids per call

    // Each service remembers its access token, which lasts one hour. It only lives in memory.
    private readonly ConcurrentDictionary<string, YouTubeService> _services = new();

    public async Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct)
    {
        var channels = new List<YouTubeChannel>();
        string? pageToken = null;

        do
        {
            var request = GetService(refreshToken).Subscriptions.List("snippet");
            request.Mine = true;
            request.MaxResults = MaxPageSize;
            request.Order = SubscriptionsResource.ListRequest.OrderEnum.Alphabetical;
            request.PageToken = pageToken;

            var page = await ExecuteAsync(request, ReadCost, ct);
            channels.AddRange((page.Items ?? []).Select(item => new YouTubeChannel(
                item.Snippet.ResourceId.ChannelId,
                item.Snippet.Title,
                item.Snippet.Thumbnails?.Default__?.Url)));
            pageToken = page.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));

        // Subscriptions can move between pages while we read them.
        return channels.DistinctBy(c => c.Id).ToList();
    }

    public async Task<Dictionary<string, string>> GetUploadsPlaylistsAsync(
        string refreshToken, IReadOnlyCollection<string> channelIds, CancellationToken ct)
    {
        var playlists = new Dictionary<string, string>();

        foreach (var ids in channelIds.Chunk(MaxPageSize))
        {
            var request = GetService(refreshToken).Channels.List("contentDetails");
            request.Id = ids;
            request.MaxResults = MaxPageSize; // the default is 5, even when asking for 50 ids

            var page = await ExecuteAsync(request, ReadCost, ct);
            foreach (var channel in page.Items ?? [])
            {
                var uploads = channel.ContentDetails?.RelatedPlaylists?.Uploads;
                if (!string.IsNullOrEmpty(uploads))
                    playlists[channel.Id] = uploads;
            }
        }

        return playlists;
    }

    public async Task<List<YouTubeUpload>> GetUploadsAsync(
        string refreshToken, string playlistId, DateTime since, IReadOnlySet<string> knownVideoIds, CancellationToken ct)
    {
        var uploads = new List<YouTubeUpload>();
        string? pageToken = null;

        do
        {
            var request = GetService(refreshToken).PlaylistItems.List("contentDetails");
            request.PlaylistId = playlistId;
            request.MaxResults = MaxPageSize;
            request.PageToken = pageToken;

            PlaylistItemListResponse page;
            try
            {
                page = await ExecuteAsync(request, ReadCost, ct);
            }
            catch (YouTubeException e) when (e.Error == YouTubeError.PlaylistNotFound)
            {
                return []; // a channel that never uploaded a video has no uploads playlist
            }

            // Private and deleted videos have no publish date.
            var recent = (page.Items ?? [])
                .Where(item => item.ContentDetails.VideoPublishedAtDateTimeOffset >= since)
                .Select(item => new YouTubeUpload(
                    item.ContentDetails.VideoId,
                    item.ContentDetails.VideoPublishedAtDateTimeOffset!.Value.UtcDateTime))
                .ToList();
            uploads.AddRange(recent);

            // The newest videos come first, so older pages only matter while this one is all news.
            var needsMore = recent.Count > 0 && !recent.Any(upload => knownVideoIds.Contains(upload.VideoId));
            pageToken = needsMore ? page.NextPageToken : null;
        } while (!string.IsNullOrEmpty(pageToken));

        return uploads;
    }

    public async Task<List<YouTubeVideo>> GetVideosAsync(
        string refreshToken, IReadOnlyCollection<string> videoIds, CancellationToken ct)
    {
        var videos = new List<YouTubeVideo>();

        foreach (var ids in videoIds.Chunk(MaxPageSize))
        {
            var request = GetService(refreshToken).Videos.List("snippet,contentDetails");
            request.Id = ids;

            var page = await ExecuteAsync(request, ReadCost, ct);
            videos.AddRange((page.Items ?? []).Select(video => new YouTubeVideo(
                video.Id,
                video.Snippet.Title,
                ParseDuration(video.ContentDetails?.Duration),
                video.Snippet.Thumbnails?.Default__?.Url)));
        }

        return videos;
    }

    public async Task<List<YouTubePlaylist>> GetPlaylistsAsync(string refreshToken, CancellationToken ct)
    {
        var playlists = new List<YouTubePlaylist>();
        string? pageToken = null;

        do
        {
            var request = GetService(refreshToken).Playlists.List("snippet,contentDetails");
            request.Mine = true;
            request.MaxResults = MaxPageSize;
            request.PageToken = pageToken;

            var page = await ExecuteAsync(request, ReadCost, ct);
            playlists.AddRange((page.Items ?? []).Select(playlist => new YouTubePlaylist(
                playlist.Id, playlist.Snippet.Title, (int)(playlist.ContentDetails?.ItemCount ?? 0))));
            pageToken = page.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));

        return playlists;
    }

    public async Task<HashSet<string>> GetPlaylistVideoIdsAsync(
        string refreshToken, string playlistId, CancellationToken ct)
    {
        var videoIds = new HashSet<string>();
        string? pageToken = null;

        do
        {
            var request = GetService(refreshToken).PlaylistItems.List("contentDetails");
            request.PlaylistId = playlistId;
            request.MaxResults = MaxPageSize;
            request.PageToken = pageToken;

            var page = await ExecuteAsync(request, ReadCost, ct);
            videoIds.UnionWith((page.Items ?? []).Select(item => item.ContentDetails.VideoId));
            pageToken = page.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));

        return videoIds;
    }

    public async Task<string> CreatePlaylistAsync(
        string refreshToken, string name, string privacy, CancellationToken ct)
    {
        var playlist = new Playlist
        {
            Snippet = new PlaylistSnippet { Title = name },
            Status = new PlaylistStatus { PrivacyStatus = privacy },
        };
        var request = GetService(refreshToken).Playlists.Insert(playlist, "snippet,status");
        return (await ExecuteAsync(request, WriteCost, ct)).Id;
    }

    public Task AddToPlaylistAsync(string refreshToken, string playlistId, string videoId, CancellationToken ct)
    {
        var item = new PlaylistItem
        {
            Snippet = new PlaylistItemSnippet
            {
                PlaylistId = playlistId,
                ResourceId = new ResourceId { Kind = "youtube#video", VideoId = videoId },
            },
        };
        return ExecuteAsync(GetService(refreshToken).PlaylistItems.Insert(item, "snippet"), WriteCost, ct);
    }

    public Task DeletePlaylistAsync(string refreshToken, string playlistId, CancellationToken ct) =>
        ExecuteAsync(GetService(refreshToken).Playlists.Delete(playlistId), WriteCost, ct);

    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        if (_services.TryRemove(refreshToken, out var service))
            service.Dispose();

        try
        {
            using var flow = CreateFlow();
            await flow.RevokeTokenAsync("user", refreshToken, ct);
        }
        catch (TokenResponseException e) when (e.Error?.Error is "invalid_token" or "invalid_grant")
        {
            // It had already expired or been revoked: nothing to do.
        }
        catch (Exception e) when (e is TokenResponseException or HttpRequestException)
        {
            throw new YouTubeException(YouTubeError.Unavailable, e);
        }
    }

    // YouTube uses ISO 8601: "PT4M13S". Live streams and premieres say "P0D".
    private static int? ParseDuration(string? duration)
    {
        if (string.IsNullOrEmpty(duration))
            return null;
        var seconds = (int)XmlConvert.ToTimeSpan(duration).TotalSeconds;
        return seconds > 0 ? seconds : null;
    }

    // The library exchanges the refresh token for a short-lived access token when needed.
    private YouTubeService GetService(string refreshToken) => _services.GetOrAdd(refreshToken, token =>
        new YouTubeService(new BaseClientService.Initializer
        {
            ApplicationName = "BunnyYTList",
            HttpClientFactory = httpClientFactory,
            // Without automatic retries: repeating "add video" could add it twice. We retry after checking.
            DefaultExponentialBackOffPolicy = ExponentialBackOffPolicy.None,
            HttpClientInitializer = new UserCredential(
                CreateFlow(), "user", new TokenResponse { RefreshToken = token }),
        }));

    private GoogleAuthorizationCodeFlow CreateFlow() => new(new GoogleAuthorizationCodeFlow.Initializer
    {
        ClientSecrets = new ClientSecrets
        {
            ClientId = config["Google:ClientId"],
            ClientSecret = config["Google:ClientSecret"],
        },
        HttpClientFactory = httpClientFactory,
    });

    // Every call goes through here: it counts the quota and
    // translates Google's exceptions into the few cases the app cares about.
    private async Task<T> ExecuteAsync<T>(YouTubeBaseServiceRequest<T> request, int cost, CancellationToken ct)
    {
        await quota.AddAsync(cost, ct);

        try
        {
            return await request.ExecuteAsync(ct);
        }
        catch (TokenResponseException e) when (e.Error?.Error == "invalid_grant")
        {
            throw new YouTubeException(YouTubeError.ReconnectRequired, e);
        }
        catch (GoogleApiException e)
        {
            var reason = e.Error?.Errors?.FirstOrDefault()?.Reason;
            logger.LogWarning("YouTube answered {Status} ({Reason})", (int)e.HttpStatusCode, reason);

            throw new YouTubeException(reason switch
            {
                "quotaExceeded" or "dailyLimitExceeded" => YouTubeError.QuotaExceeded,
                "authError" or "insufficientPermissions" => YouTubeError.ReconnectRequired,
                "videoNotFound" => YouTubeError.VideoUnavailable,
                "playlistNotFound" => YouTubeError.PlaylistNotFound,
                "youtubeSignupRequired" => YouTubeError.ChannelRequired,
                _ => YouTubeError.Unavailable,
            }, e);
        }
        catch (Exception e) when (e is TokenResponseException or HttpRequestException)
        {
            throw new YouTubeException(YouTubeError.Unavailable, e);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new YouTubeException(YouTubeError.Unavailable, e); // Google took too long
        }
    }
}
