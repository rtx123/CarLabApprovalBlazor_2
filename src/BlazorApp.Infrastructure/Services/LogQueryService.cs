using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Shared filter of the logs page. Times are UTC; To is exclusive.</summary>
public record LogFilter(DateTime FromUtc, DateTime ToUtc, string? User = null, string? Search = null);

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
}

public class LogQueryService(IDbContextFactory<AppDbContext> dbFactory) : ILogQueryService
{
    /// <summary>Levels that count as "the user had an error" (red on the map).</summary>
    public static readonly string[] ErrorLevels = ["Error", "Critical"];

    public async Task<PagedResult<ActivityLog>> SearchActivityAsync(LogFilter f, ActivityType? type, int page, int pageSize,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.ActivityLogs.AsNoTracking().Where(a => a.TimestampUtc >= f.FromUtc && a.TimestampUtc < f.ToUtc);
        if (type is ActivityType t) q = q.Where(a => a.Type == t);
        if (Text(f.User) is { } u) q = q.Where(a => (a.UserName != null && a.UserName.Contains(u)) || (a.Email != null && a.Email.Contains(u)));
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
        if (Text(f.User) is { } u) q = q.Where(l => l.UserName != null && l.UserName.Contains(u));
        if (Text(f.Search) is { } s)
            q = q.Where(l => l.Message.Contains(s) || l.Category.Contains(s)
                             || (l.RequestPath != null && l.RequestPath.Contains(s)) || (l.Exception != null && l.Exception.Contains(s)));
        return await PageAsync(q.OrderByDescending(l => l.TimestampUtc).ThenByDescending(l => l.Id), page, pageSize, ct);
    }

    public async Task<UserLocationMap> GetUserLocationsAsync(LogFilter f, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Each user's most recent row that carries coordinates in the period.
        var located = db.ActivityLogs.AsNoTracking().Where(a => a.UserId != null && a.Latitude != null && a.Longitude != null
                                                               && a.TimestampUtc >= f.FromUtc && a.TimestampUtc < f.ToUtc);
        if (Text(f.User) is { } u) located = located.Where(a => (a.UserName != null && a.UserName.Contains(u)) || (a.Email != null && a.Email.Contains(u)));
        var latest = await located
            .Where(a => !located.Any(b => b.UserId == a.UserId
                                          && (b.TimestampUtc > a.TimestampUtc || (b.TimestampUtc == a.TimestampUtc && b.Id > a.Id))))
            .ToListAsync(ct);

        // Errors per user in the same period.
        var errors = await db.AppLogs.AsNoTracking()
            .Where(l => l.UserId != null && ErrorLevels.Contains(l.Level) && l.TimestampUtc >= f.FromUtc && l.TimestampUtc < f.ToUtc)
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
