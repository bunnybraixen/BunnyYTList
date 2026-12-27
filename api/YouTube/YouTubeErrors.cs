namespace BunnyYTList.Api.YouTube;

public enum YouTubeError { ReconnectRequired, QuotaExceeded, Unavailable }

public class YouTubeException(YouTubeError error, Exception? inner = null)
    : Exception($"YouTube error: {error}", inner)
{
    public YouTubeError Error { get; } = error;
}

public static class YouTubeErrorHandling
{
    // Any endpoint can let a YouTubeException escape: here it becomes a JSON code for the frontend.
    public static void UseYouTubeErrors(this WebApplication app) => app.Use(async (context, next) =>
    {
        try
        {
            await next(context);
        }
        catch (YouTubeException e)
        {
            var (status, code) = e.Error switch
            {
                YouTubeError.ReconnectRequired => (StatusCodes.Status409Conflict, "reconnect_required"),
                YouTubeError.QuotaExceeded => (StatusCodes.Status429TooManyRequests, "quota_exceeded"),
                _ => (StatusCodes.Status502BadGateway, "youtube_unavailable"),
            };
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new { code });
        }
    });
}
