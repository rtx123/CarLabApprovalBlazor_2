namespace BlazorApp.Domain.Entities;

public class AppUser
{
    public int Id { get; set; }
    public required string UserName { get; set; }
    public required string Email { get; set; }

    /// <summary>Home branch.</summary>
    public int BranchId { get; set; }
    public Branch? Branch { get; set; }

    public byte[]? DigitalSignature { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Branches this user may approve for (replaces the legacy "1-3-4" string).</summary>
    public ICollection<UserBranchAuthorization> AuthorizedBranches { get; set; } = [];
    public ICollection<ApprovalDecision> Decisions { get; set; } = [];

    /// <summary>A user can hold many roles.</summary>
    public ICollection<UserRole> Roles { get; set; } = [];

    /// <summary>True when any of the user's roles allows approving. Requires Roles.Role to be loaded.</summary>
    public bool CanApprove => Roles.Any(r => r.Role?.CanApprove == true);

    public bool HasRole(string roleName) => Roles.Any(r => r.Role?.Name == roleName);
}
