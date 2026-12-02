namespace BlazorApp.Domain.Entities;

/// <summary>A named role (Roles table). Users get roles through <see cref="UserRole"/>, so one user can hold many.</summary>
public class Role
{
    public int Id { get; set; }

    /// <summary>Unique code name, e.g. "BranchHead". See <see cref="RoleNames"/>.</summary>
    public required string Name { get; set; }
    public required string NameAr { get; set; }
    public string? NameEn { get; set; }

    /// <summary>Holders of this role may approve / reject requests in their authorized branches.</summary>
    public bool CanApprove { get; set; }

    public ICollection<UserRole> Users { get; set; } = [];
}

/// <summary>Built-in role names (seeded into the Roles table).</summary>
public static class RoleNames
{
    public const string Viewer = "Viewer";
    public const string BranchHead = "BranchHead";
    public const string DelegatedApprover = "DelegatedApprover";
    public const string GeneralSupervisor = "GeneralSupervisor";
}
