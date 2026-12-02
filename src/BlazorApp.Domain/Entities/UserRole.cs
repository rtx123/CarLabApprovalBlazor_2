namespace BlazorApp.Domain.Entities;

/// <summary>Link between a user and one of their roles (UserRoles table).</summary>
public class UserRole
{
    public int UserId { get; set; }
    public AppUser? User { get; set; }

    public int RoleId { get; set; }
    public Role? Role { get; set; }
}
