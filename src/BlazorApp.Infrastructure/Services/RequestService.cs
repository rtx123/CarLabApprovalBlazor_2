using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Overdue = request still pending past the decision target (same definition as the delay alerts).</summary>
public enum RequestState { All, Pending, Overdue, Approved, Rejected }

public record RequestQuery(
    int UserId,
    string? Search = null,
    RequestState State = RequestState.Pending,
    int Page = 1,
    int PageSize = 10,
    int? BranchId = null,
    ResultStatus? Result = null,
    RequestSort Sort = RequestSort.Default,
    bool Descending = false,
    bool BranchByArabicName = true);

/// <summary>Columns the requests table can be sorted by. Default = newest first (overdue view: longest waiting first).</summary>
public enum RequestSort { Default, Certificate, Vin, Importer, Branch, LabResult, Status }

public record RequestRow(
    int Id,
    string CertificateNo,
    string ChassisNo,
    string? ImporterName,
    string BranchNameAr,
    string? BranchNameEn,
    ResultStatus ResultStatus,
    decimal? PortCode,
    ApprovalDecisionType? Decision,
    string? DecidedBy,
    DateTime? DecidedUtc,
    DateTime CreatedUtc);

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

/// <summary>Error is a stable code (see <see cref="DecisionErrors"/>) so the UI can show it in the user's language.</summary>
public record DecisionResult(int Applied, int Skipped, string? Error = null);

public static class DecisionErrors
{
    public const string NoSelection = "no-selection";
    public const string NotAllowed = "not-allowed";
}

public interface IRequestService
{
    Task<IReadOnlyList<AppUser>> GetActiveUsersAsync(CancellationToken ct = default);
    Task<AppUser?> GetUserAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<Branch>> GetAuthorizedBranchesAsync(int userId, CancellationToken ct = default);
    Task<PagedResult<RequestRow>> SearchAsync(RequestQuery query, CancellationToken ct = default);
    Task<DecisionResult> DecideAsync(int userId, IReadOnlyCollection<int> requestIds,
        ApprovalDecisionType decision, string? notes, CancellationToken ct = default);
}

public class RequestService(IDbContextFactory<AppDbContext> dbFactory, IOptions<DashboardOptions> dashboardOptions,
    DataChangeNotifier changes) : IRequestService
{
    public async Task<IReadOnlyList<AppUser>> GetActiveUsersAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.UserName).ToListAsync(ct);
    }

    public async Task<AppUser?> GetUserAsync(int userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().Include(u => u.Roles).ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
    }

    public async Task<IReadOnlyList<Branch>> GetAuthorizedBranchesAsync(int userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.UserBranchAuthorizations.AsNoTracking()
            .Where(a => a.UserId == userId).Select(a => a.Branch!).OrderBy(b => b.Id).ToListAsync(ct);
    }

    public async Task<PagedResult<RequestRow>> SearchAsync(RequestQuery q, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var overdueCutoff = DateTime.UtcNow.AddHours(-Math.Max(1, dashboardOptions.Value.SlaHours));

        // Only requests in branches this user is authorized for.
        var branchIds = db.UserBranchAuthorizations.Where(a => a.UserId == q.UserId).Select(a => a.BranchId);
        var query = db.CarLabRequests.AsNoTracking().Where(r => branchIds.Contains(r.BranchId));
        // Optional narrowing; the authorization filter above still applies, so a
        // branch the user isn't authorized for simply returns nothing.
        if (q.BranchId is int bid) query = query.Where(r => r.BranchId == bid);
        if (q.Result is ResultStatus res) query = query.Where(r => r.ResultStatus == res);

        query = q.State switch
        {
            RequestState.Pending => query.Where(r => !r.Decisions.Any()),
            RequestState.Overdue => query.Where(r => !r.Decisions.Any() && r.CreatedUtc < overdueCutoff),
            RequestState.Approved => query.Where(r => r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved)),
            RequestState.Rejected => query.Where(r => r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Rejected)),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(r => r.ChassisNo.Contains(s) || r.CertificateNo.Contains(s)
                                     || (r.ImporterName != null && r.ImporterName.Contains(s)));
        }

        var total = await query.CountAsync(ct);
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 100);

        var items = await Order(query, q)
            .Skip((page - 1) * size).Take(size)
            .Select(r => new RequestRow(
                r.Id, r.CertificateNo, r.ChassisNo, r.ImporterName, r.Branch!.NameAr, r.Branch!.NameEn,
                r.ResultStatus, r.PortCode,
                r.Decisions.OrderByDescending(d => d.DecidedUtc).Select(d => (ApprovalDecisionType?)d.Decision).FirstOrDefault(),
                r.Decisions.OrderByDescending(d => d.DecidedUtc).Select(d => d.User!.UserName).FirstOrDefault(),
                r.Decisions.OrderByDescending(d => d.DecidedUtc).Select(d => (DateTime?)d.DecidedUtc).FirstOrDefault(),
                r.CreatedUtc))
            .ToListAsync(ct);

        return new PagedResult<RequestRow>(items, total, page, size);
    }

    /// <summary>Applies the column sort chosen in the table header; Id is the final tie-breaker so paging is stable.</summary>
    private static IOrderedQueryable<CarLabRequest> Order(IQueryable<CarLabRequest> query, RequestQuery q)
    {
        var desc = q.Descending;
        IOrderedQueryable<CarLabRequest> By<TKey>(System.Linq.Expressions.Expression<Func<CarLabRequest, TKey>> key) =>
            desc ? query.OrderByDescending(key) : query.OrderBy(key);

        var ordered = q.Sort switch
        {
            RequestSort.Certificate => By(r => r.CertificateNo),
            RequestSort.Vin => By(r => r.ChassisNo),
            RequestSort.Importer => By(r => r.ImporterName),
            RequestSort.Branch => q.BranchByArabicName
                ? By(r => r.Branch!.NameAr)
                : By(r => r.Branch!.NameEn ?? r.Branch!.NameAr),
            RequestSort.LabResult => By(r => r.ResultStatus),
            // Pending rows (no decision) first, then by latest decision; within that, by when it was decided
            // (or, while pending, by when it arrived, i.e. waiting time).
            RequestSort.Status => desc
                ? query.OrderByDescending(r => r.Decisions.OrderByDescending(d => d.DecidedUtc).Select(d => (ApprovalDecisionType?)d.Decision).FirstOrDefault())
                       .ThenByDescending(r => r.Decisions.Max(d => (DateTime?)d.DecidedUtc) ?? r.CreatedUtc)
                : query.OrderBy(r => r.Decisions.OrderByDescending(d => d.DecidedUtc).Select(d => (ApprovalDecisionType?)d.Decision).FirstOrDefault())
                       .ThenBy(r => r.Decisions.Max(d => (DateTime?)d.DecidedUtc) ?? r.CreatedUtc),
            // No column chosen. Overdue: longest-waiting first (most urgent). Everything else: newest first.
            _ => q.State == RequestState.Overdue
                ? query.OrderBy(r => r.CreatedUtc)
                : query.OrderByDescending(r => r.CreatedUtc)
        };

        var idDesc = q.Sort == RequestSort.Default ? q.State != RequestState.Overdue : desc;
        return idDesc ? ordered.ThenByDescending(r => r.Id) : ordered.ThenBy(r => r.Id);
    }

    public async Task<DecisionResult> DecideAsync(int userId, IReadOnlyCollection<int> requestIds,
        ApprovalDecisionType decision, string? notes, CancellationToken ct = default)
    {
        if (requestIds.Count == 0) return new DecisionResult(0, 0, DecisionErrors.NoSelection);

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var canApprove = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive
            && u.Roles.Any(r => r.Role!.CanApprove), ct);
        if (!canApprove)
            return new DecisionResult(0, requestIds.Count, DecisionErrors.NotAllowed);

        var allowedBranches = await db.UserBranchAuthorizations.Where(a => a.UserId == userId)
            .Select(a => a.BranchId).ToListAsync(ct);

        // Re-check on the server: must be authorized for the branch and still pending.
        var eligible = await db.CarLabRequests
            .Where(r => requestIds.Contains(r.Id) && allowedBranches.Contains(r.BranchId) && !r.Decisions.Any())
            .Select(r => r.Id).ToListAsync(ct);

        var now = DateTime.UtcNow;
        db.ApprovalDecisions.AddRange(eligible.Select(id => new ApprovalDecision
        {
            CarLabRequestId = id,
            UserId = userId,
            Decision = decision,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DecidedUtc = now
        }));
        await db.SaveChangesAsync(ct);
        if (eligible.Count > 0) changes.NotifyRequestsChanged();

        return new DecisionResult(eligible.Count, requestIds.Count - eligible.Count);
    }
}
