using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Services;
using Google.Apis.YouTube.v3;
using IHttpClientFactory = Google.Apis.Http.IHttpClientFactory;

namespace BunnyYTList.Api.YouTube;

public class GoogleYouTubeClient(
    IConfiguration config, IHttpClientFactory httpClientFactory, ILogger<GoogleYouTubeClient> logger) : IYouTubeClient
{
    public Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct) =>
        CallAsync(async () =>
        {
            using var service = CreateService(refreshToken);
            var channels = new List<YouTubeChannel>();
            string? pageToken = null;

            do
            {
                // Costs 1 quota unit per page.
                var request = service.Subscriptions.List("snippet");
                request.Mine = true;
                request.MaxResults = 50;
                request.Order = SubscriptionsResource.ListRequest.OrderEnum.Alphabetical;
                request.PageToken = pageToken;

                var page = await request.ExecuteAsync(ct);
                channels.AddRange((page.Items ?? []).Select(item => new YouTubeChannel(
                    item.Snippet.ResourceId.ChannelId,
                    item.Snippet.Title,
                    item.Snippet.Thumbnails?.Default__?.Url)));
                pageToken = page.NextPageToken;
            } while (!string.IsNullOrEmpty(pageToken));

            // Subscriptions can move between pages while we read them.
            return channels.DistinctBy(c => c.Id).ToList();
        });

    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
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

    // The library exchanges the refresh token for a short-lived access token when needed.
    private YouTubeService CreateService(string refreshToken) => new(new BaseClientService.Initializer
    {
        ApplicationName = "BunnyYTList",
        HttpClientFactory = httpClientFactory,
        HttpClientInitializer = new UserCredential(
            CreateFlow(), "user", new TokenResponse { RefreshToken = refreshToken }),
    });

    private GoogleAuthorizationCodeFlow CreateFlow() => new(new GoogleAuthorizationCodeFlow.Initializer
    {
        ClientSecrets = new ClientSecrets
        {
            ClientId = config["Google:ClientId"],
            ClientSecret = config["Google:ClientSecret"],
        },
        HttpClientFactory = httpClientFactory,
    });

    // Translates Google's exceptions into the few cases the app cares about.
    private async Task<T> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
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
                _ => YouTubeError.Unavailable,
            }, e);
        }
        catch (Exception e) when (e is TokenResponseException or HttpRequestException)
        {
            throw new YouTubeException(YouTubeError.Unavailable, e);
        }
    }
}
