using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BunnyYTList.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<QuotaUsage> QuotaUsage => Set<QuotaUsage>();

    // ASP.NET Core stores here the keys that encrypt cookies and tokens.
    // The keys themselves are encrypted with DATA_PROTECTION_CERT.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(u => u.GoogleId).IsUnique();
        modelBuilder.Entity<User>().Property(u => u.LastSyncError).HasConversion<string>();

        modelBuilder.Entity<Subscription>().HasKey(s => new { s.UserId, s.ChannelId });

        // Makes "latest videos of these channels" fast.
        modelBuilder.Entity<Video>().HasIndex(v => new { v.ChannelId, v.PublishedAt });
    }
}
