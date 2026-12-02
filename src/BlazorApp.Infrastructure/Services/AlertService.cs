using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Services;

public record AlertItem(int Id, string CertificateNo, string BranchNameAr, string? BranchNameEn,
    double WaitHours, bool Overdue, double HoursFromSla);

/// <param name="Overdue">Pending conforming requests already waiting longer than the target.</param>
/// <param name="DueSoon">Pending conforming requests within <see cref="WarnHours"/> of the target.</param>
public record AlertSummary(int Overdue, int DueSoon, int SlaHours, int WarnHours, IReadOnlyList<AlertItem> Items)
{
    public int Total => Overdue + DueSoon;
    public static AlertSummary Empty(int sla, int warn) => new(0, 0, sla, warn, []);
}

public interface IAlertService
{
    /// <summary>Delay alerts for the branches the user is authorized for: every request awaiting a decision,
    /// whatever its lab result (conforming or not), so the numbers agree with the dashboard and the "Overdue" filter.</summary>
    Task<AlertSummary> GetAsync(int userId, int maxItems = 8, CancellationToken ct = default);
}

public class AlertService(IDbContextFactory<AppDbContext> dbFactory, IOptions<DashboardOptions> options) : IAlertService
{
    public async Task<AlertSummary> GetAsync(int userId, int maxItems = 8, CancellationToken ct = default)
    {
        var sla = Math.Max(1, options.Value.SlaHours);
        var warn = Math.Clamp(options.Value.WarnHours, 0, sla);
        var now = DateTime.UtcNow;
        var overdueCutoff = now.AddHours(-sla);            // created before this  => overdue
        var warnCutoff = now.AddHours(-(sla - warn));      // created before this  => overdue or due soon

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)) return AlertSummary.Empty(sla, warn);

        var branchIds = db.UserBranchAuthorizations.Where(a => a.UserId == userId).Select(a => a.BranchId);
        var alerting = db.CarLabRequests.AsNoTracking()
            .Where(r => branchIds.Contains(r.BranchId)
                        && !r.Decisions.Any()
                        && r.CreatedUtc < warnCutoff);

        var overdue = await alerting.CountAsync(r => r.CreatedUtc < overdueCutoff, ct);
        var dueSoon = await alerting.CountAsync(r => r.CreatedUtc >= overdueCutoff, ct);

        var items = (await alerting.OrderBy(r => r.CreatedUtc).Take(maxItems)
                .Select(r => new { r.Id, r.CertificateNo, r.CreatedUtc, r.Branch!.NameAr, r.Branch.NameEn })
                .ToListAsync(ct))
            .Select(r =>
            {
                var wait = Math.Max(0, (now - r.CreatedUtc).TotalHours);
                return new AlertItem(r.Id, r.CertificateNo, r.NameAr, r.NameEn, wait, wait > sla, Math.Abs(wait - sla));
            }).ToList();

        return new AlertSummary(overdue, dueSoon, sla, warn, items);
    }
}
