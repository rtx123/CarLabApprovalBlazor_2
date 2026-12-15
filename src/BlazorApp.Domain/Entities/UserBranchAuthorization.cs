namespace BlazorApp.Domain.Entities;

public class UserBranchAuthorization
{
    public int UserId { get; set; }
    public AppUser? User { get; set; }

    public int BranchId { get; set; }
    public Branch? Branch { get; set; }

    /// <summary>True = approval branch (may approve / reject its requests, and view them).
    /// False = viewer branch (may only view them).</summary>
    public bool CanApprove { get; set; } = true;
}
