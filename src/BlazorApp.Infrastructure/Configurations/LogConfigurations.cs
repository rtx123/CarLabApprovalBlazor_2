using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlazorApp.Infrastructure.Configurations;

public class AppLogConfig : IEntityTypeConfiguration<AppLog>
{
    public void Configure(EntityTypeBuilder<AppLog> b)
    {
        b.ToTable("AppLogs");
        b.Property(x => x.Level).HasMaxLength(20);
        b.Property(x => x.Category).HasMaxLength(300);
        b.Property(x => x.EventName).HasMaxLength(200);
        b.Property(x => x.UserName).HasMaxLength(250);
        b.Property(x => x.RequestMethod).HasMaxLength(10);
        b.Property(x => x.RequestPath).HasMaxLength(500);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.TraceId).HasMaxLength(64);
        b.Property(x => x.MachineName).HasMaxLength(100);
        b.HasIndex(x => x.TimestampUtc);
        b.HasIndex(x => new { x.Level, x.TimestampUtc });
    }
}

public class WorkerLogConfig : IEntityTypeConfiguration<WorkerLog>
{
    public void Configure(EntityTypeBuilder<WorkerLog> b)
    {
        // The table belongs to the external worker: map it, but never let migrations create or change it.
        b.ToTable("WorkerLog", t => t.ExcludeFromMigrations());
        b.Property(x => x.JobName).HasMaxLength(100);
    }
}

public class ActivityLogConfig : IEntityTypeConfiguration<ActivityLog>
{
    public void Configure(EntityTypeBuilder<ActivityLog> b)
    {
        b.ToTable("ActivityLogs");
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.UserName).HasMaxLength(250);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Path).HasMaxLength(500);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.Details).HasMaxLength(1000);
        b.Property(x => x.UserAgent).HasMaxLength(512);
        b.Property(x => x.Browser).HasMaxLength(50);
        b.Property(x => x.BrowserVersion).HasMaxLength(30);
        b.Property(x => x.OperatingSystem).HasMaxLength(50);
        b.Property(x => x.DeviceType).HasMaxLength(20);
        b.Property(x => x.Language).HasMaxLength(100);
        b.Property(x => x.ScreenSize).HasMaxLength(20);
        b.Property(x => x.TimeZone).HasMaxLength(64);
        // decimal(9,6) ≈ 10 cm precision and prints exactly in the map link below.
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.LocationStatus).HasMaxLength(20);
        b.Property(x => x.MapUrl).HasMaxLength(100).HasComputedColumnSql(
            "CASE WHEN [Latitude] IS NULL OR [Longitude] IS NULL THEN NULL " +
            "ELSE CONCAT(N'https://www.google.com/maps?q=', [Latitude], N',', [Longitude]) END", stored: false);
        b.HasIndex(x => x.TimestampUtc);
        b.HasIndex(x => new { x.UserId, x.TimestampUtc });
        b.HasIndex(x => new { x.Type, x.TimestampUtc });
    }
}
