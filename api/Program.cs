using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.Playlists;
using BunnyYTList.Api.Sync;
using BunnyYTList.Api.Videos;
using BunnyYTList.Api.YouTube;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

// "dotnet run -- generate-key" prints a value for DATA_PROTECTION_CERT and exits.
if (args is ["generate-key"])
{
    Console.WriteLine(DataProtectionCertificate.Generate());
    return;
}

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Fail at startup with a clear message instead of later with a strange error.
string[] requiredSettings =
    ["ConnectionStrings:Default", "Google:ClientId", "Google:ClientSecret", "AllowedEmails", "PublicUrl", "DataProtectionCert"];
var missing = requiredSettings.Where(key => string.IsNullOrWhiteSpace(config[key])).ToList();
if (missing.Count > 0)
    throw new InvalidOperationException($"Missing settings: {string.Join(", ", missing)}. Check your .env file.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        config.GetConnectionString("Default"),
        // Free databases go to sleep: the first connection may fail while they wake up.
        npgsql => npgsql.EnableRetryOnFailure()));

builder.Services.AddDataProtection()
    .SetApplicationName("BunnyYTList")
    .PersistKeysToDbContext<AppDbContext>()
    .ProtectKeysWithCertificate(DataProtectionCertificate.Load(config["DataProtectionCert"]!));

builder.Services.AddSingleton<TokenProtector>();
builder.Services.AddSingleton<Google.Apis.Http.IHttpClientFactory, Google.Apis.Http.HttpClientFactory>();
builder.Services.AddSingleton<IYouTubeClient, GoogleYouTubeClient>();
builder.Services.AddSingleton<IQuotaTracker, QuotaTracker>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SyncService>();

builder.Services.AddScoped<PlaylistService>();

// Registered twice on purpose: the endpoints need the same worker that ASP.NET runs in the background.
builder.Services.AddSingleton<SyncWorker>();
builder.Services.AddHostedService(services => services.GetRequiredService<SyncWorker>());
builder.Services.AddSingleton<PlaylistWorker>();
builder.Services.AddHostedService(services => services.GetRequiredService<PlaylistWorker>());

builder.Services.AddGoogleLogin(config);
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();

// The API sits behind the Next.js proxy, so it uses the configured public address
// to build the OAuth redirect URI and to decide if cookies are Secure.
var publicUrl = new Uri(config["PublicUrl"]!);
app.Use((context, next) =>
{
    context.Response.Headers.CacheControl = "no-store"; // personal data: no proxy may keep a copy
    context.Request.Scheme = publicUrl.Scheme;
    context.Request.Host = new HostString(publicUrl.Authority); // without the default port: Google compares it exactly
    return next(context);
});

// CSRF: another site cannot add a custom header to a request without CORS permission, which we never give.
app.Use((context, next) =>
{
    var method = context.Request.Method;
    var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
    if (isRead || context.Request.Headers.ContainsKey("X-BunnyYTList"))
        return next(context);

    context.Response.StatusCode = StatusCodes.Status403Forbidden;
    return Task.CompletedTask;
});

app.UseYouTubeErrors();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api");
api.MapGet("/health", () => Results.Ok());
api.MapAuthEndpoints();
api.MapSyncEndpoints();
api.MapVideoEndpoints();
api.MapPlaylistEndpoints();

app.Run();
