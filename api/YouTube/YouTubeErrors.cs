namespace BunnyYTList.Api.YouTube;

public enum YouTubeError { ReconnectRequired, QuotaExceeded, Unavailable }

public class YouTubeException(YouTubeError error, Exception? inner = null)
    : Exception($"YouTube error: {error}", inner)
{
    public YouTubeError Error { get; } = error;
}

public static class YouTubeErrorHandling
{
    // The frontend knows these codes and shows a message for each one.
    public static string ToCode(this YouTubeError error) => error switch
    {
        YouTubeError.ReconnectRequired => "reconnect_required",
        YouTubeError.QuotaExceeded => "quota_exceeded",
        _ => "youtube_unavailable",
    };

    // Any endpoint can let a YouTubeException escape: here it becomes a JSON code for the frontend.
    public static void UseYouTubeErrors(this WebApplication app) => app.Use(async (context, next) =>
    {
        try
        {
            await next(context);
        }
        catch (YouTubeException e)
        {
            context.Response.StatusCode = e.Error switch
            {
                YouTubeError.ReconnectRequired => StatusCodes.Status409Conflict,
                YouTubeError.QuotaExceeded => StatusCodes.Status429TooManyRequests,
                _ => StatusCodes.Status502BadGateway,
            };
            await context.Response.WriteAsJsonAsync(new { code = e.Error.ToCode() });
        }
    });
}
