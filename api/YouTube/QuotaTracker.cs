using BunnyYTList.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.YouTube;

public interface IQuotaTracker
{
    Task AddAsync(int units, CancellationToken ct);
}

public class QuotaTracker(IServiceScopeFactory scopes, TimeProvider clock) : IQuotaTracker
{
    public const int DailyLimit = 10_000;

    private static readonly TimeZoneInfo Pacific = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Pacific).DateTime);

    public async Task AddAsync(int units, CancellationToken ct)
    {
        // Several calls run at the same time and a DbContext is not thread-safe: each one uses its own.
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var day = Today(clock);

        // EF turns the {values} into SQL parameters, so this is safe from SQL injection.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "QuotaUsage" ("Day", "Units") VALUES ({day}, {units})
            ON CONFLICT ("Day") DO UPDATE SET "Units" = "QuotaUsage"."Units" + EXCLUDED."Units"
            """, ct);
    }
}
