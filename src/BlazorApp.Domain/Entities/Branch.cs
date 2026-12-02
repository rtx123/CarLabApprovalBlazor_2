namespace BlazorApp.Domain.Entities;

public class Branch
{
    public int Id { get; set; }
    public required string NameAr { get; set; }
    public string? NameEn { get; set; }

    public ICollection<AppUser> Users { get; set; } = [];
}
