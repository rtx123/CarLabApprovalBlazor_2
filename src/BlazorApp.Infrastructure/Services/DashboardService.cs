using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Services;

public class DashboardOptions
{
    public const string Section = "Dashboard";

    /// <summary>Target time (hours) from the moment a lab result is ready until a decision is made.
    /// Decisions slower than this - and requests still waiting longer than this - count as delayed.</summary>
    public int SlaHours { get; set; } = 48;

    /// <summary>Early warning: a pending request is flagged "due soon" once it is within this many hours of the target.</summary>
    public int WarnHours { get; set; } = 12;
}

/// <param name="Days">Only requests created in the last N days; null = all time.</param>
/// <param name="Result">null = all lab results; Passed = conforming only; Failed = non-conforming only.</param>
public record DashboardQuery(int UserId, int? BranchId = null, int? Days = 30, ResultStatus? Result = null);

public record BranchStat(int BranchId, string NameAr, string? NameEn,
    int Total, int NonConforming, int Pending, int Approved, int Rejected, int Decided, int DecidedLate, double? AvgHours)
{
    public double? LateRate => Decided == 0 ? null : DecidedLate * 100.0 / Decided;
}

public record PendingItem(int Id, string CertificateNo, string ChassisNo, string? Importer,
    string BranchNameAr, string? BranchNameEn, double WaitHours, bool Overdue, ResultStatus Result);

public record DashboardData(
    int SlaHours, DateTime GeneratedUtc,
    int Total, int Conforming, int NonConforming, int Pending, int Approved, int Rejected,
    int PendingOverdue, double? OldestPendingHours,
    int Decided, int DecidedLate,
    double? AvgHours, double? MedianHours, double? MinHours, double? MaxHours,
    int[] PendingAging,                       // <24h, 24-48h, 48-72h, >72h
    IReadOnlyList<BranchStat> Branches,
    IReadOnlyList<PendingItem> LongestWaiting)
{
    /// <summary>Share of decided requests that were approved.</summary>
    public double? ApprovalRate => Decided == 0 ? null : Approved * 100.0 / Decided;
    /// <summary>Decisions that took longer than the target, as a share of all decisions.</summary>
    public double? LateDecisionRate => Decided == 0 ? null : DecidedLate * 100.0 / Decided;
    /// <summary>Pending requests already waiting longer than the target, as a share of all pending.</summary>
    public double? OverduePendingRate => Pending == 0 ? null : PendingOverdue * 100.0 / Pending;
    /// <summary>(late decisions + overdue pending) / all vehicles in scope.</summary>
    public double? OverallDelayRate => Total == 0 ? null : (DecidedLate + PendingOverdue) * 100.0 / Total;

    public static DashboardData Empty(int sla) => new(sla, DateTime.UtcNow, 0, 0, 0, 0, 0, 0, 0, null, 0, 0, null, null, null, null,
        [0, 0, 0, 0], [], []);
}

public interface IDashboardService
{
    Task<DashboardData> GetAsync(DashboardQuery query, CancellationToken ct = default);
}

public class DashboardService(IDbContextFactory<AppDbContext> dbFactory, IOptions<DashboardOptions> options) : IDashboardService
{
    private sealed record Row(int Id, int BranchId, DateTime Created, DateTime? DecidedUtc, ApprovalDecisionType? Decision, ResultStatus Result);

    public async Task<DashboardData> GetAsync(DashboardQuery q, CancellationToken ct = default)
    {
        var sla = Math.Max(1, options.Value.SlaHours);
        var now = DateTime.UtcNow;

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (!await db.Users.AnyAsync(u => u.Id == q.UserId && u.IsActive, ct)) return DashboardData.Empty(sla);

        // Scope: vehicles (conforming and non-conforming) in branches this user is authorized for,
        // optionally narrowed to one lab result.
        var branchIds = db.UserBranchAuthorizations.Where(a => a.UserId == q.UserId).Select(a => a.BranchId);
        var scope = db.CarLabRequests.AsNoTracking().Where(r => branchIds.Contains(r.BranchId));
        if (q.Result is ResultStatus res) scope = scope.Where(r => r.ResultStatus == res);
        if (q.BranchId is int bid) scope = scope.Where(r => r.BranchId == bid);
        if (q.Days is int days) { var since = now.AddDays(-days); scope = scope.Where(r => r.CreatedUtc >= since); }

        // One compact row per request: when it became ready, and its first decision (if any).
        var rows = await scope.Select(r => new Row(
            r.Id, r.BranchId, r.CreatedUtc,
            r.Decisions.OrderBy(d => d.DecidedUtc).Select(d => (DateTime?)d.DecidedUtc).FirstOrDefault(),
            r.Decisions.OrderBy(d => d.DecidedUtc).Select(d => (ApprovalDecisionType?)d.Decision).FirstOrDefault(),
            r.ResultStatus))
            .ToListAsync(ct);

        if (rows.Count == 0) return DashboardData.Empty(sla);

        static double Hours(DateTime from, DateTime to) => Math.Max(0, (to - from).TotalHours);

        var decided = rows.Where(r => r.DecidedUtc is not null).ToList();
        var pending = rows.Where(r => r.DecidedUtc is null).ToList();
        var durations = decided.Select(r => Hours(r.Created, r.DecidedUtc!.Value)).OrderBy(x => x).ToList();
        var waits = pending.Select(r => Hours(r.Created, now)).ToList();

        double? Median() => durations.Count == 0 ? null
            : durations.Count % 2 == 1 ? durations[durations.Count / 2]
            : (durations[durations.Count / 2 - 1] + durations[durations.Count / 2]) / 2;

        var aging = new[]
        {
            waits.Count(w => w < 24), waits.Count(w => w >= 24 && w < 48),
            waits.Count(w => w >= 48 && w < 72), waits.Count(w => w >= 72)
        };

        // Per branch
        var branchNames = await db.Branches.AsNoTracking()
            .Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        var branches = rows.GroupBy(r => r.BranchId).Select(g =>
        {
            var dec = g.Where(r => r.DecidedUtc is not null).ToList();
            var durs = dec.Select(r => Hours(r.Created, r.DecidedUtc!.Value)).ToList();
            branchNames.TryGetValue(g.Key, out var b);
            return new BranchStat(g.Key, b?.NameAr ?? g.Key.ToString(), b?.NameEn,
                g.Count(), g.Count(r => r.Result == ResultStatus.Failed), g.Count(r => r.DecidedUtc is null),
                g.Count(r => r.Decision == ApprovalDecisionType.Approved),
                g.Count(r => r.Decision == ApprovalDecisionType.Rejected),
                dec.Count, durs.Count(d => d > sla), durs.Count == 0 ? null : durs.Average());
        }).OrderByDescending(b => b.Total).ToList();

        // Longest-waiting pending requests (details fetched only for the top few)
        var topIds = pending.OrderBy(r => r.Created).Take(5).Select(r => r.Id).ToList();
        var detail = await db.CarLabRequests.AsNoTracking().Where(r => topIds.Contains(r.Id))
            .Select(r => new { r.Id, r.CertificateNo, r.ChassisNo, r.ImporterName, r.CreatedUtc, r.ResultStatus, r.Branch!.NameAr, r.Branch.NameEn })
            .ToListAsync(ct);
        var longest = detail.OrderBy(d => d.CreatedUtc).Select(d =>
        {
            var w = Hours(d.CreatedUtc, now);
            return new PendingItem(d.Id, d.CertificateNo, d.ChassisNo, d.ImporterName, d.NameAr, d.NameEn, w, w > sla, d.ResultStatus);
        }).ToList();

        return new DashboardData(
            sla, now,
            rows.Count,
            rows.Count(r => r.Result == ResultStatus.Passed), rows.Count(r => r.Result == ResultStatus.Failed),
            pending.Count,
            rows.Count(r => r.Decision == ApprovalDecisionType.Approved),
            rows.Count(r => r.Decision == ApprovalDecisionType.Rejected),
            waits.Count(w => w > sla), waits.Count == 0 ? null : waits.Max(),
            decided.Count, durations.Count(d => d > sla),
            durations.Count == 0 ? null : durations.Average(), Median(),
            durations.Count == 0 ? null : durations.First(), durations.Count == 0 ? null : durations.Last(),
            aging, branches, longest);
    }
}
