using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Shared filter of the logs page. Times are UTC; To is exclusive. Empty / null UserIds = all users.</summary>
public record LogFilter(DateTime FromUtc, DateTime ToUtc, IReadOnlyCollection<int>? UserIds = null, string? Search = null);

/// <summary>Browser and network of a user's most recent activity row (for the "online now" list).</summary>
public record LastClientInfo(int UserId, string? Browser, string? OperatingSystem, string? DeviceType, string? IpAddress);

/// <summary>An entry of the logs page's user filter.</summary>
public record LogUserOption(int Id, string UserName, string Email, bool IsActive);

/// <summary>A user's latest known location in the period, with how many errors they had in it.</summary>
public record UserLocationPoint(
    int UserId, string? UserName, string? Email,
    decimal Latitude, decimal Longitude, double? AccuracyMeters, DateTime LocatedUtc,
    string? Browser, string? OperatingSystem, string? IpAddress,
    int ErrorCount, DateTime? LastErrorUtc, string? LastErrorMessage);

public record UserLocationMap(IReadOnlyList<UserLocationPoint> Points, int UsersWithErrorsWithoutLocation);

public interface ILogQueryService
{
    Task<PagedResult<ActivityLog>> SearchActivityAsync(LogFilter f, ActivityType? type, int page, int pageSize, CancellationToken ct = default);
    Task<PagedResult<AppLog>> SearchAppLogsAsync(LogFilter f, string? level, int page, int pageSize, CancellationToken ct = default);
    Task<UserLocationMap> GetUserLocationsAsync(LogFilter f, CancellationToken ct = default);
    /// <summary>Worker job runs; the user filter does not apply. Null = this database has no WorkerLog table.</summary>
    Task<PagedResult<WorkerLog>?> SearchWorkerLogsAsync(LogFilter f, string? jobName, bool? success, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetWorkerJobNamesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LogUserOption>> GetUserOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, LastClientInfo>> GetLastClientInfoAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default);
}

public class LogQueryService(IDbContextFactory<AppDbContext> dbFactory) : ILogQueryService
{
    /// <summary>Levels that count as "the user had an error" (red on the map).</summary>
    public static readonly string[] ErrorLevels = ["Error", "Critical"];

    /// <summary>SQL Server error "Invalid object name": the table does not exist.</summary>
    private const int InvalidObjectName = 208;

    public async Task<PagedResult<ActivityLog>> SearchActivityAsync(LogFilter f, ActivityType? type, int page, int pageSize,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.ActivityLogs.AsNoTracking().Where(a => a.TimestampUtc >= f.FromUtc && a.TimestampUtc < f.ToUtc);
        if (type is ActivityType t) q = q.Where(a => a.Type == t);
        if (f.UserIds is { Count: > 0 } ids) q = q.Where(a => a.UserId != null && ids.Contains(a.UserId.Value));
        if (Text(f.Search) is { } s)
            q = q.Where(a => (a.Path != null && a.Path.Contains(s)) || (a.IpAddress != null && a.IpAddress.Contains(s))
                             || (a.Browser != null && a.Browser.Contains(s)) || (a.Details != null && a.Details.Contains(s)));
        return await PageAsync(q.OrderByDescending(a => a.TimestampUtc).ThenByDescending(a => a.Id), page, pageSize, ct);
    }

    public async Task<PagedResult<AppLog>> SearchAppLogsAsync(LogFilter f, string? level, int page, int pageSize,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.AppLogs.AsNoTracking().Where(l => l.TimestampUtc >= f.FromUtc && l.TimestampUtc < f.ToUtc);
        if (!string.IsNullOrEmpty(level)) q = q.Where(l => l.Level == level);
        if (f.UserIds is { Count: > 0 } ids) q = q.Where(l => l.UserId != null && ids.Contains(l.UserId.Value));
        if (Text(f.Search) is { } s)
            q = q.Where(l => l.Message.Contains(s) || l.Category.Contains(s)
                             || (l.RequestPath != null && l.RequestPath.Contains(s)) || (l.Exception != null && l.Exception.Contains(s)));
        return await PageAsync(q.OrderByDescending(l => l.TimestampUtc).ThenByDescending(l => l.Id), page, pageSize, ct);
    }

    public async Task<PagedResult<WorkerLog>?> SearchWorkerLogsAsync(LogFilter f, string? jobName, bool? success,
        int page, int pageSize, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.WorkerLogs.AsNoTracking().Where(w => w.StartedUtc >= f.FromUtc && w.StartedUtc < f.ToUtc);
        if (!string.IsNullOrEmpty(jobName)) q = q.Where(w => w.JobName == jobName);
        if (success is bool ok) q = q.Where(w => w.Success == ok);
        if (Text(f.Search) is { } s)
            q = q.Where(w => w.JobName.Contains(s) || (w.ErrorMessage != null && w.ErrorMessage.Contains(s)));
        try
        {
            return await PageAsync(q.OrderByDescending(w => w.StartedUtc).ThenByDescending(w => w.Id), page, pageSize, ct);
        }
        catch (SqlException ex) when (ex.Number == InvalidObjectName)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<string>> GetWorkerJobNamesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        try
        {
            return await db.WorkerLogs.Select(w => w.JobName).Distinct().OrderBy(n => n).ToListAsync(ct);
        }
        catch (SqlException ex) when (ex.Number == InvalidObjectName)
        {
            return [];
        }
    }

    public async Task<UserLocationMap> GetUserLocationsAsync(LogFilter f, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Each user's most recent row that carries coordinates in the period.
        var located = db.ActivityLogs.AsNoTracking().Where(a => a.UserId != null && a.Latitude != null && a.Longitude != null
                                                               && a.TimestampUtc >= f.FromUtc && a.TimestampUtc < f.ToUtc);
        if (f.UserIds is { Count: > 0 } ids) located = located.Where(a => ids.Contains(a.UserId!.Value));
        var latest = await located
            .Where(a => !located.Any(b => b.UserId == a.UserId
                                          && (b.TimestampUtc > a.TimestampUtc || (b.TimestampUtc == a.TimestampUtc && b.Id > a.Id))))
            .ToListAsync(ct);

        // Errors per user in the same period (same users as the filter).
        var errorLogs = db.AppLogs.AsNoTracking()
            .Where(l => l.UserId != null && ErrorLevels.Contains(l.Level) && l.TimestampUtc >= f.FromUtc && l.TimestampUtc < f.ToUtc);
        if (f.UserIds is { Count: > 0 } errIds) errorLogs = errorLogs.Where(l => errIds.Contains(l.UserId!.Value));
        var errors = await errorLogs
            .GroupBy(l => l.UserId!.Value)
            .Select(g => new
            {
                UserId = g.Key,
                Count = g.Count(),
                Last = g.OrderByDescending(l => l.TimestampUtc).Select(l => new { l.TimestampUtc, l.Message }).First()
            })
            .ToDictionaryAsync(x => x.UserId, ct);

        var points = latest.Select(a =>
        {
            errors.TryGetValue(a.UserId!.Value, out var e);
            return new UserLocationPoint(a.UserId!.Value, a.UserName, a.Email, a.Latitude!.Value, a.Longitude!.Value,
                a.AccuracyMeters, a.TimestampUtc, a.Browser, a.OperatingSystem, a.IpAddress,
                e?.Count ?? 0, e?.Last.TimestampUtc, e?.Last.Message);
        }).OrderByDescending(p => p.ErrorCount).ThenBy(p => p.UserName).ToList();

        var withLocation = points.Select(p => p.UserId).ToHashSet();
        return new UserLocationMap(points, errors.Keys.Count(id => !withLocation.Contains(id)));
    }

    public async Task<IReadOnlyList<LogUserOption>> GetUserOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking()
            .OrderByDescending(u => u.IsActive).ThenBy(u => u.UserName)
            .Select(u => new LogUserOption(u.Id, u.UserName, u.Email, u.IsActive))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<int, LastClientInfo>> GetLastClientInfoAsync(IReadOnlyCollection<int> userIds,
        CancellationToken ct = default)
    {
        if (userIds.Count == 0) return new Dictionary<int, LastClientInfo>();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = db.ActivityLogs.AsNoTracking().Where(a => a.UserId != null && userIds.Contains(a.UserId.Value) && a.Browser != null);
        var latestIds = rows.GroupBy(a => a.UserId).Select(g => g.Max(a => a.Id));
        return await rows.Where(a => latestIds.Contains(a.Id))
            .Select(a => new LastClientInfo(a.UserId!.Value, a.Browser, a.OperatingSystem, a.DeviceType, a.IpAddress))
            .ToDictionaryAsync(x => x.UserId, ct);
    }

    private static async Task<PagedResult<T>> PageAsync<T>(IQueryable<T> q, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var total = await q.CountAsync(ct);
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<T>(items, total, page, pageSize);
    }

    private static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
