using System.Security.Claims;
using BunnyYTList.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Auth;

public static class AuthSetup
{
    // Read subscriptions and manage playlists. "youtube.readonly" cannot create them.
    public const string YouTubeScope = "https://www.googleapis.com/auth/youtube";

    public static void AddGoogleLogin(this IServiceCollection services, IConfiguration config)
    {
        var allowedEmails = config["AllowedEmails"]!
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "bunny_session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                // Secure whenever PublicUrl is https (only http://localhost is not).
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(30);

                // This is an API: answer 401/403 instead of redirecting to a login page.
                options.Events.OnRedirectToLogin = context => SetStatus(context, 401);
                options.Events.OnRedirectToAccessDenied = context => SetStatus(context, 403);

                // Removing an email from the list also closes its open sessions.
                options.Events.OnValidatePrincipal = context =>
                {
                    var email = context.Principal?.FindFirstValue(ClaimTypes.Email);
                    if (email is null || !allowedEmails.Contains(email))
                        context.RejectPrincipal();
                    return Task.CompletedTask;
                };
            })
            // This handler implements the authorization code flow, including "state" and PKCE.
            .AddGoogle(options =>
            {
                options.ClientId = config["Google:ClientId"]!;
                options.ClientSecret = config["Google:ClientSecret"]!;
                options.CallbackPath = "/api/auth/google/callback";
                options.AccessType = "offline"; // asks Google for a refresh token
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Safari drops Secure cookies on http://localhost

                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("email");
                options.Scope.Add(YouTubeScope);

                options.Events.OnCreatingTicket = context => SaveUserAsync(context, allowedEmails);
                options.Events.OnRemoteFailure = context =>
                {
                    var code = context.Failure is LoginException e ? e.Code : "login_failed";
                    context.HttpContext.RequestServices.GetRequiredService<ILogger<TokenProtector>>()
                        .LogWarning(context.Failure, "Google login failed");
                    context.Response.Redirect($"/?error={code}");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });
    }

    // Runs after Google confirmed who the user is and before the session cookie is created.
    private static async Task SaveUserAsync(OAuthCreatingTicketContext context, HashSet<string> allowedEmails)
    {
        var googleId = context.Principal!.GetGoogleId();
        var email = context.Principal!.FindFirstValue(ClaimTypes.Email);
        var emailVerified = context.User.TryGetProperty("email_verified", out var verified)
            && verified.ValueKind == System.Text.Json.JsonValueKind.True;

        if (email is null || !emailVerified || !allowedEmails.Contains(email))
            throw new LoginException("not_allowed");

        // Google lets the user uncheck individual permissions in the consent screen.
        var grantedScopes = context.TokenResponse.Response!.RootElement
            .GetProperty("scope").GetString()!.Split(' ');
        if (!grantedScopes.Contains(YouTubeScope))
            throw new LoginException("missing_permission");

        if (context.RefreshToken is null)
            throw new LoginException("login_failed");

        var services = context.HttpContext.RequestServices;
        var db = services.GetRequiredService<AppDbContext>();
        var encryptedToken = services.GetRequiredService<TokenProtector>().Encrypt(context.RefreshToken);

        var user = await db.Users.SingleOrDefaultAsync(u => u.GoogleId == googleId);
        if (user is null)
        {
            db.Users.Add(new User { GoogleId = googleId, Email = email, EncryptedRefreshToken = encryptedToken });
        }
        else
        {
            user.Email = email;
            user.EncryptedRefreshToken = encryptedToken;
            user.NeedsReconnect = false;
        }

        await db.SaveChangesAsync();
    }

    public static string GetGoogleId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private class LoginException(string code) : Exception($"Login rejected: {code}")
    {
        public string Code { get; } = code;
    }
}
