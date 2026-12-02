namespace BlazorApp.Domain.Entities;

public class UserBranchAuthorization
{
    public int UserId { get; set; }
    public AppUser? User { get; set; }

    public int BranchId { get; set; }
    public Branch? Branch { get; set; }
}
