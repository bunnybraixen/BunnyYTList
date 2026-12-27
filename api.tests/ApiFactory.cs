using System.Net;
using System.Text;
using BunnyYTList.Api.Auth;
using BunnyYTList.Api.Data;
using BunnyYTList.Api.YouTube;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BunnyYTList.Api.Tests;

// Starts the real API in memory, with its own temporary database and a fake Google.
public class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly string Certificate = DataProtectionCertificate.Generate();

    private static readonly string TestServer =
        Environment.GetEnvironmentVariable("TEST_DB") ?? "Host=localhost;Port=5433;Username=bunny;Password=bunny";

    public string ConnectionString { get; init; } = $"{TestServer};Database=test_{Guid.NewGuid():N}";
    public FakeYouTubeClient YouTube { get; } = new();

    // What the fake Google answers during login.
    public string Email { get; set; } = "me@example.com";
    public string GrantedScope { get; set; } = $"openid email {AuthSetup.YouTubeScope}";
    public string RefreshToken { get; set; } = "refresh-1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Google:ClientId", "client-id");
        builder.UseSetting("Google:ClientSecret", "client-secret");
        builder.UseSetting("AllowedEmails", "me@example.com, friend@example.com");
        builder.UseSetting("PublicUrl", "https://bunny.test");
        builder.UseSetting("DataProtectionCert", Certificate);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IYouTubeClient>(YouTube);
            services.Configure<GoogleOptions>(GoogleDefaults.AuthenticationScheme,
                options => options.BackchannelHttpHandler = new FakeHttpHandler(AnswerAsGoogle));
        });
    }

    private HttpResponseMessage AnswerAsGoogle(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath.EndsWith("/token")
            ? FakeHttpHandler.Json($$"""
                {"access_token":"access","token_type":"Bearer","expires_in":3600,
                 "refresh_token":"{{RefreshToken}}","scope":"{{GrantedScope}}"}
                """)
            : FakeHttpHandler.Json($$"""{"sub":"google-1","email":"{{Email}}","email_verified":true}""");

    public HttpClient CreateBrowser()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://bunny.test"),
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add("X-BunnyYTList", "1");
        return client;
    }

    // Follows the same steps as a browser: login -> Google -> callback.
    public static async Task<HttpResponseMessage> LoginAsync(HttpClient browser)
    {
        var login = await browser.GetAsync("/api/auth/login");
        var state = QueryHelpers.ParseQuery(login.Headers.Location!.Query)["state"].ToString();
        return await browser.GetAsync($"/api/auth/google/callback?code=abc&state={Uri.EscapeDataString(state)}");
    }

    public async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public override async ValueTask DisposeAsync()
    {
        await QueryDbAsync(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
    }
}

public class FakeYouTubeClient : IYouTubeClient
{
    public List<YouTubeChannel> Channels { get; } = [new("UC1", "Canal uno", null)];
    public YouTubeError? Error { get; set; }
    public List<string> TokensUsed { get; } = [];
    public List<string> RevokedTokens { get; } = [];

    public Task<List<YouTubeChannel>> GetSubscriptionsAsync(string refreshToken, CancellationToken ct)
    {
        TokensUsed.Add(refreshToken);
        return Error is { } error ? throw new YouTubeException(error) : Task.FromResult(Channels);
    }

    public Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        RevokedTokens.Add(refreshToken);
        return Task.CompletedTask;
    }
}

public class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(answer(request));

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
