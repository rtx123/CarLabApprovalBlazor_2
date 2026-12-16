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
    DateTime CreatedUtc,
    bool CanResend,
    bool ResendPending,
    bool AnySent,
    bool AnyUnsent,
    bool HasResend,
    DateTime? CustomSentUtc,
    bool CanDecide = false)
{
    /// <summary>Customs state of an approved request; None for requests that are not approved.</summary>
    public CustomsRowStatus Customs =>
        Decision != ApprovalDecisionType.Approved ? CustomsRowStatus.None
        : AnyUnsent ? (HasResend ? CustomsRowStatus.ResendPending : CustomsRowStatus.NotSent)
        : AnySent ? (HasResend ? CustomsRowStatus.Resent : CustomsRowStatus.Sent)
        : CustomsRowStatus.NotSent;
}

public enum CustomsRowStatus { None, NotSent, Sent, ResendPending, Resent }

public enum ResendResult { Queued, NotAllowed, NotEligible }

public enum TimelineStep { Received, Approved, Rejected, ResendRequested, SentToCustoms, WaitingForCustoms, SendFailed }

/// <summary>One step in a request's history. Utc is null when the time is not recorded.</summary>
public record TimelineEntry(TimelineStep Step, DateTime? Utc, string? UserName = null, string? Email = null, string? Notes = null);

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

    /// <summary>Queues an approved request, already sent to Customs, to be sent again: adds a copy of its first
    /// approval as "not sent", recording who asked for it.</summary>
    Task<ResendResult> ResendToCustomsAsync(int userId, int requestId, CancellationToken ct = default);

    /// <summary>History of a request, oldest step first. Empty if the user is not authorized for its branch.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(int userId, int requestId, CancellationToken ct = default);

    /// <summary>Timeline of a request found by certificate number (General Search); empty when it is not in the local database.</summary>
    Task<IReadOnlyList<TimelineEntry>> GetTimelineByCertificateAsync(string certificateNo, CancellationToken ct = default);
    /// <summary>Of the given certificate numbers, those that have a local request or a Customs send log (so a timeline exists).</summary>
    Task<HashSet<string>> GetCertificatesWithTimelineAsync(IEnumerable<string> certificateNos, CancellationToken ct = default);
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
                                     || (r.ImporterName != null && r.ImporterName.Contains(s))
                                     || db.InspectionResultHeaders.Any(h => h.CarLabRequestId == r.Id
                                                                           && h.SadadBillNo != null && h.SadadBillNo.Contains(s)));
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
                r.CreatedUtc,
                // Sent at least once, with nothing still waiting to be sent.
                r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved && d.SentToCustomsStatus == CustomsSendStatus.Sent)
                    && !r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved && d.SentToCustomsStatus == CustomsSendStatus.NotSent),
                r.Decisions.Any(d => d.ResentUserID != null && d.SentToCustomsStatus == CustomsSendStatus.NotSent),
                r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved && d.SentToCustomsStatus == CustomsSendStatus.Sent),
                r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved && d.SentToCustomsStatus == CustomsSendStatus.NotSent),
                r.Decisions.Any(d => d.Decision == ApprovalDecisionType.Approved && d.ResentUserID != null),
                r.Decisions.Where(d => d.SentToCustomsStatus == CustomsSendStatus.Sent).Max(d => d.CustomSentTime),
                // Approval branch (not viewer-only): only these rows may be approved / rejected / resent.
                db.UserBranchAuthorizations.Any(a => a.UserId == q.UserId && a.BranchId == r.BranchId && a.CanApprove)))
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

        // Only approval branches (not viewer-only ones) may be decided.
        var allowedBranches = await db.UserBranchAuthorizations.Where(a => a.UserId == userId && a.CanApprove)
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

    public async Task<ResendResult> ResendToCustomsAsync(int userId, int requestId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Same rights as approving: an approver role, and an approval branch for the request.
        var canApprove = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive
            && u.Roles.Any(r => r.Role!.CanApprove), ct);
        var inBranch = await db.CarLabRequests.AnyAsync(r => r.Id == requestId
            && db.UserBranchAuthorizations.Any(a => a.UserId == userId && a.BranchId == r.BranchId && a.CanApprove), ct);
        if (!canApprove || !inBranch) return ResendResult.NotAllowed;

        var approvals = await db.ApprovalDecisions.AsNoTracking()
            .Where(d => d.CarLabRequestId == requestId && d.Decision == ApprovalDecisionType.Approved)
            .OrderBy(d => d.DecidedUtc).ThenBy(d => d.Id)
            .ToListAsync(ct);

        // Re-check on the server: someone else may have pressed Resend since the page was loaded.
        if (!approvals.Any(d => d.SentToCustomsStatus == CustomsSendStatus.Sent)
            || approvals.Any(d => d.SentToCustomsStatus == CustomsSendStatus.NotSent))
            return ResendResult.NotEligible;

        var first = approvals[0];
        db.ApprovalDecisions.Add(new ApprovalDecision
        {
            CarLabRequestId = first.CarLabRequestId,
            UserId = first.UserId,
            Decision = first.Decision,
            Notes = first.Notes,
            DecidedUtc = first.DecidedUtc,
            SentToCustomsStatus = CustomsSendStatus.NotSent,
            ResentUserID = userId
        });
        await db.SaveChangesAsync(ct);
        changes.NotifyRequestsChanged();

        return ResendResult.Queued;
    }

    public async Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(int userId, int requestId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var request = await db.CarLabRequests.AsNoTracking()
            .Where(r => r.Id == requestId
                && db.UserBranchAuthorizations.Any(a => a.UserId == userId && a.BranchId == r.BranchId))
            .Select(r => new { r.Id, r.CreatedUtc })
            .FirstOrDefaultAsync(ct);
        return request is null ? [] : await BuildTimelineAsync(db, request.Id, request.CreatedUtc, ct);
    }

    public async Task<HashSet<string>> GetCertificatesWithTimelineAsync(IEnumerable<string> certificateNos, CancellationToken ct = default)
    {
        var nos = certificateNos.Select(n => n.Trim()).Where(n => n.Length > 0).Distinct().ToList();
        if (nos.Count == 0) return [];
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var inRequests = await db.CarLabRequests.AsNoTracking()
            .Where(r => r.CertificateNo != null && nos.Contains(r.CertificateNo)).Select(r => r.CertificateNo!).ToListAsync(ct);
        var inSends = await db.CustomsSendLogs.AsNoTracking()
            .Where(l => nos.Contains(l.CertificateNo)).Select(l => l.CertificateNo).ToListAsync(ct);
        return inRequests.Concat(inSends).ToHashSet();
    }

    public async Task<IReadOnlyList<TimelineEntry>> GetTimelineByCertificateAsync(string certificateNo, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var no = certificateNo.Trim();
        var request = await db.CarLabRequests.AsNoTracking()
            .Where(r => r.CertificateNo == no)
            .Select(r => new { r.Id, r.CreatedUtc })
            .FirstOrDefaultAsync(ct);
        var timeline = request is null ? [] : (await BuildTimelineAsync(db, request.Id, request.CreatedUtc, ct)).ToList();

        // Sends pressed in General Search (separate log table) follow the request's own steps, oldest first.
        var sends = await db.CustomsSendLogs.AsNoTracking().Include(l => l.User)
            .Where(l => l.CertificateNo == no).OrderBy(l => l.SentUtc).ToListAsync(ct);
        timeline.AddRange(sends.Select(l => new TimelineEntry(
            l.Succeeded ? TimelineStep.SentToCustoms : TimelineStep.SendFailed, l.SentUtc, l.User?.UserName, l.User?.Email)));
        return timeline;
    }

    private static async Task<IReadOnlyList<TimelineEntry>> BuildTimelineAsync(AppDbContext db, int requestId, DateTime createdUtc, CancellationToken ct)
    {
        // The original decision first, then each resend in the order it was asked for.
        var decisions = (await db.ApprovalDecisions.AsNoTracking().Include(d => d.User)
                .Where(d => d.CarLabRequestId == requestId)
                .ToListAsync(ct))
            .OrderBy(d => d.ResentUserID != null).ThenBy(d => d.Id)
            .ToList();

        var resenderIds = decisions.Where(d => d.ResentUserID != null).Select(d => d.ResentUserID!.Value).Distinct().ToList();
        var resenders = await db.Users.AsNoTracking().Where(u => resenderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var timeline = new List<TimelineEntry> { new(TimelineStep.Received, createdUtc) };
        foreach (var d in decisions)
        {
            // Who the following Customs step belongs to: the approver, or whoever asked for the resend.
            AppUser? by;
            if (d.ResentUserID is int resenderId)
            {
                by = resenders.GetValueOrDefault(resenderId);
                // A resend copies the original DecidedUtc, so the time it was asked for is not recorded.
                timeline.Add(new(TimelineStep.ResendRequested, null, by?.UserName, by?.Email));
            }
            else
            {
                by = d.User;
                var step = d.Decision == ApprovalDecisionType.Approved ? TimelineStep.Approved : TimelineStep.Rejected;
                timeline.Add(new(step, d.DecidedUtc, by?.UserName, by?.Email, d.Notes));
            }

            if (d.SentToCustomsStatus == CustomsSendStatus.Sent)
                timeline.Add(new(TimelineStep.SentToCustoms, d.CustomSentTime, by?.UserName, by?.Email));
            else if (d.Decision == ApprovalDecisionType.Approved)
                timeline.Add(new(TimelineStep.WaitingForCustoms, null));
        }
        return timeline;
    }
}
