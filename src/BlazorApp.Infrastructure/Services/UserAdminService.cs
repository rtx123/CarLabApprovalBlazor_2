using System.Net.Mail;
using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BlazorApp.Infrastructure.Services;

/// <summary>One row of the users page.</summary>
public record UserListItem(
    int Id, string UserName, string Email, bool IsActive,
    int BranchId, string BranchNameAr, string? BranchNameEn,
    IReadOnlyList<int> RoleIds, IReadOnlyList<int> ViewerBranchIds, IReadOnlyList<int> ApprovalBranchIds);

/// <summary>The add / edit form. Id = 0 adds a new user.</summary>
public class UserEditModel
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public int BranchId { get; set; }
    public bool IsActive { get; set; } = true;
    public HashSet<int> RoleIds { get; set; } = [];
    /// <summary>Branches whose requests the user may only view.</summary>
    public HashSet<int> ViewerBranchIds { get; set; } = [];
    /// <summary>Branches whose requests the user may view and approve / reject.</summary>
    public HashSet<int> ApprovalBranchIds { get; set; } = [];
}

public enum UserSaveError { None, Required, InvalidEmail, EmailTaken, UnknownBranch, UnknownRole, NotFound, SelfLockout }

public record UserSaveResult(UserSaveError Error, int UserId = 0)
{
    public bool Ok => Error == UserSaveError.None;
}

public interface IUserAdminService
{
    Task<IReadOnlyList<UserListItem>> ListAsync(string? search, CancellationToken ct = default);
    Task<IReadOnlyList<Role>> GetRolesAsync(CancellationToken ct = default);

    /// <summary>Registered users with any of these e-mails (case-insensitive), to flag AD search results already added.</summary>
    Task<IReadOnlyList<UserListItem>> FindByEmailsAsync(IReadOnlyCollection<string> emails, CancellationToken ct = default);
    Task<IReadOnlyList<Branch>> GetBranchesAsync(CancellationToken ct = default);

    /// <summary>Adds or updates a user with their roles and authorized branches.
    /// <paramref name="actorUserId"/> is the signed-in admin, who cannot lock themself out.</summary>
    Task<UserSaveResult> SaveAsync(UserEditModel m, int actorUserId, CancellationToken ct = default);
}

public class UserAdminService(IDbContextFactory<AppDbContext> dbFactory, ILogger<UserAdminService> logger) : IUserAdminService
{
    /// <summary>Roles that open the users page (see <see cref="RoleNames.UsersAccess"/>).</summary>
    private static readonly string[] AdminRoles = [RoleNames.UserAdmin];

    public async Task<IReadOnlyList<UserListItem>> ListAsync(string? search, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(u => u.UserName.Contains(s) || u.Email.Contains(s));
        }
        return await Project(q.OrderByDescending(u => u.IsActive).ThenBy(u => u.UserName)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UserListItem>> FindByEmailsAsync(IReadOnlyCollection<string> emails, CancellationToken ct = default)
    {
        var list = emails.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList();
        if (list.Count == 0) return [];
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Project(db.Users.AsNoTracking().Where(u => list.Contains(u.Email))).ToListAsync(ct);
    }

    private static IQueryable<UserListItem> Project(IQueryable<AppUser> q) =>
        q.Select(u => new UserListItem(u.Id, u.UserName, u.Email, u.IsActive,
            u.BranchId, u.Branch!.NameAr, u.Branch.NameEn,
            u.Roles.Select(r => r.RoleId).ToList(),
            u.AuthorizedBranches.Where(b => !b.CanApprove).Select(b => b.BranchId).ToList(),
            u.AuthorizedBranches.Where(b => b.CanApprove).Select(b => b.BranchId).ToList()));

    public async Task<IReadOnlyList<Role>> GetRolesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Roles.AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Branch>> GetBranchesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Branches.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
    }

    public async Task<UserSaveResult> SaveAsync(UserEditModel m, int actorUserId, CancellationToken ct = default)
    {
        var userName = m.UserName.Trim();
        var email = m.Email.Trim().ToLowerInvariant();
        if (userName.Length == 0 || email.Length == 0 || m.BranchId == 0) return new(UserSaveError.Required);
        if (userName.Length > 250 || email.Length > 256 || !IsEmail(email)) return new(UserSaveError.InvalidEmail);

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var branchIds = await db.Branches.Select(b => b.Id).ToListAsync(ct);
        if (!branchIds.Contains(m.BranchId) || m.ViewerBranchIds.Concat(m.ApprovalBranchIds).Any(id => !branchIds.Contains(id)))
            return new(UserSaveError.UnknownBranch);
        var roles = await db.Roles.AsNoTracking().ToListAsync(ct);
        if (m.RoleIds.Any(id => roles.All(r => r.Id != id))) return new(UserSaveError.UnknownRole);

        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != m.Id, ct)) return new(UserSaveError.EmailTaken);

        AppUser user;
        if (m.Id == 0)
        {
            user = new AppUser { UserName = userName, Email = email };
            db.Users.Add(user);
        }
        else
        {
            var found = await db.Users.Include(u => u.Roles).Include(u => u.AuthorizedBranches)
                .FirstOrDefaultAsync(u => u.Id == m.Id, ct);
            if (found is null) return new(UserSaveError.NotFound);
            user = found;

            // An admin editing their own account must keep access to this page and stay active.
            if (user.Id == actorUserId)
            {
                var keepsAdmin = roles.Any(r => m.RoleIds.Contains(r.Id) && AdminRoles.Contains(r.Name));
                if (!m.IsActive || !keepsAdmin) return new(UserSaveError.SelfLockout);
            }
        }

        // An approval branch already lets the user view it, so it is not also kept as a viewer branch.
        var viewerIds = m.ViewerBranchIds.Except(m.ApprovalBranchIds).ToHashSet();

        var before = Describe(user.IsActive, user.BranchId, user.Roles.Select(r => r.RoleId),
            user.AuthorizedBranches.Where(b => !b.CanApprove).Select(b => b.BranchId),
            user.AuthorizedBranches.Where(b => b.CanApprove).Select(b => b.BranchId), roles);

        user.UserName = userName;
        user.Email = email;
        user.BranchId = m.BranchId;
        user.IsActive = m.IsActive;

        user.Roles.Where(r => !m.RoleIds.Contains(r.RoleId)).ToList().ForEach(r => user.Roles.Remove(r));
        foreach (var id in m.RoleIds.Where(id => user.Roles.All(r => r.RoleId != id)))
            user.Roles.Add(new UserRole { RoleId = id });

        user.AuthorizedBranches.Where(b => !viewerIds.Contains(b.BranchId) && !m.ApprovalBranchIds.Contains(b.BranchId))
            .ToList().ForEach(b => user.AuthorizedBranches.Remove(b));
        foreach (var id in viewerIds.Concat(m.ApprovalBranchIds))
        {
            var canApprove = m.ApprovalBranchIds.Contains(id);
            var row = user.AuthorizedBranches.FirstOrDefault(b => b.BranchId == id);
            if (row is null) user.AuthorizedBranches.Add(new UserBranchAuthorization { BranchId = id, CanApprove = canApprove });
            else row.CanApprove = canApprove;
        }

        await db.SaveChangesAsync(ct);

        // Audit trail in AppLogs (who changed whom, before and after).
        var after = Describe(user.IsActive, user.BranchId, m.RoleIds, viewerIds, m.ApprovalBranchIds, roles);
        if (m.Id == 0)
            logger.LogInformation("User admin {ActorId} added user {UserId} ({Email}): {After}", actorUserId, user.Id, email, after);
        else
            logger.LogInformation("User admin {ActorId} changed user {UserId} ({Email}): {Before} -> {After}", actorUserId, user.Id, email, before, after);

        return new(UserSaveError.None, user.Id);
    }

    private static string Describe(bool active, int branchId, IEnumerable<int> roleIds, IEnumerable<int> viewerBranchIds, IEnumerable<int> approvalBranchIds, IReadOnlyList<Role> roles) =>
        $"active={active}, branch={branchId}, roles=[{string.Join(",", roles.Where(r => roleIds.Contains(r.Id)).Select(r => r.Name))}], " +
        $"viewerBranches=[{string.Join(",", viewerBranchIds.Order())}], approvalBranches=[{string.Join(",", approvalBranchIds.Order())}]";

    private static bool IsEmail(string s) =>
        MailAddress.TryCreate(s, out var a) && a.Address == s && s.Contains('.', StringComparison.Ordinal);
}
