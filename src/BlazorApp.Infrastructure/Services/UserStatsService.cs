using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Decisions one user made in the period.</summary>
public record UserDecisionStat(int UserId, string UserName, string Email, bool IsActive, bool CanApprove,
    int Approved, int Rejected, DateTime? LastDecisionUtc)
{
    public int Total => Approved + Rejected;
}

public record UserStats(int TotalUsers, int ActiveUsers, IReadOnlyList<UserDecisionStat> Decisions)
{
    public int InactiveUsers => TotalUsers - ActiveUsers;
    public int Approved => Decisions.Sum(d => d.Approved);
    public int Rejected => Decisions.Sum(d => d.Rejected);
}

public interface IUserStatsService
{
    /// <summary>User counts, and approve / reject decisions per user in the dashboard's period, branch and result filter.
    /// Lists every user who made a decision, plus active users who may approve but made none.</summary>
    Task<UserStats> GetAsync(int? days, int? branchId, ResultStatus? result, CancellationToken ct = default);
}

public class UserStatsService(IDbContextFactory<AppDbContext> dbFactory) : IUserStatsService
{
    public async Task<UserStats> GetAsync(int? days, int? branchId, ResultStatus? result, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var total = await db.Users.CountAsync(ct);
        var active = await db.Users.CountAsync(u => u.IsActive, ct);

        // Resends to Customs are copies of an approval, not new decisions.
        var decisions = db.ApprovalDecisions.AsNoTracking().Where(x => x.ResentUserID == null);
        if (days is int d) { var from = DateTime.UtcNow.AddDays(-d); decisions = decisions.Where(x => x.DecidedUtc >= from); }
        if (branchId is int b) decisions = decisions.Where(x => x.CarLabRequest!.BranchId == b);
        if (result is ResultStatus r) decisions = decisions.Where(x => x.CarLabRequest!.ResultStatus == r);

        var perUser = await decisions
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Approved = g.Count(x => x.Decision == ApprovalDecisionType.Approved),
                Rejected = g.Count(x => x.Decision == ApprovalDecisionType.Rejected),
                Last = g.Max(x => x.DecidedUtc)
            })
            .ToDictionaryAsync(x => x.UserId, ct);

        var decidedIds = perUser.Keys.ToList();
        var users = await db.Users.AsNoTracking()
            .Where(u => decidedIds.Contains(u.Id) || (u.IsActive && u.Roles.Any(ur => ur.Role!.CanApprove)))
            .Select(u => new { u.Id, u.UserName, u.Email, u.IsActive, CanApprove = u.Roles.Any(ur => ur.Role!.CanApprove) })
            .ToListAsync(ct);

        var stats = users.Select(u =>
            {
                perUser.TryGetValue(u.Id, out var p);
                return new UserDecisionStat(u.Id, u.UserName, u.Email, u.IsActive, u.CanApprove,
                    p?.Approved ?? 0, p?.Rejected ?? 0, p?.Last);
            })
            .OrderByDescending(s => s.Approved).ThenByDescending(s => s.Total).ThenBy(s => s.UserName)
            .ToList();

        return new UserStats(total, active, stats);
    }
}
