using BlazorApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BlazorApp.Web.Logging;

/// <summary>How long log rows are kept ("LogRetention" in appsettings.json). 0 or less = keep forever.</summary>
public sealed class LogRetentionOptions
{
    public const string Section = "LogRetention";
    public int AppLogsDays { get; set; } = 180;
    public int ActivityLogsDays { get; set; } = 180;
}

/// <summary>
/// Deletes AppLogs / ActivityLogs rows older than the configured number of days: shortly after start-up,
/// then once a day. Deletes in small batches so the tables are never locked for long.
/// </summary>
public sealed class DbLogRetention(
    IDbContextFactory<AppDbContext> dbFactory,
    IOptionsMonitor<LogRetentionOptions> options,
    ILogger<DbLogRetention> logger) : BackgroundService
{
    private const int BatchSize = 5_000;
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRunDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await CleanUpAsync(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { /* shutting down */ }
    }

    private async Task CleanUpAsync(CancellationToken ct)
    {
        var o = options.CurrentValue;
        try
        {
            var app = o.AppLogsDays > 0
                ? await DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-o.AppLogsDays),
                    (db, cutoff) => db.AppLogs.Where(x => x.TimestampUtc < cutoff).OrderBy(x => x.Id), ct)
                : 0;
            var activity = o.ActivityLogsDays > 0
                ? await DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-o.ActivityLogsDays),
                    (db, cutoff) => db.ActivityLogs.Where(x => x.TimestampUtc < cutoff).OrderBy(x => x.Id), ct)
                : 0;

            if (app + activity > 0)
                logger.LogInformation(
                    "Log retention removed {AppLogs} AppLogs row(s) older than {AppDays} days and {ActivityLogs} ActivityLogs row(s) older than {ActivityDays} days",
                    app, o.AppLogsDays, activity, o.ActivityLogsDays);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Log retention clean-up failed; it will run again in {Hours} hours", Interval.TotalHours);
        }
    }

    private async Task<int> DeleteOlderThanAsync<T>(DateTime cutoff,
        Func<AppDbContext, DateTime, IQueryable<T>> rows, CancellationToken ct)
    {
        var total = 0;
        int deleted;
        do
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            deleted = await rows(db, cutoff).Take(BatchSize).ExecuteDeleteAsync(ct);
            total += deleted;
        } while (deleted == BatchSize);
        return total;
    }
}
