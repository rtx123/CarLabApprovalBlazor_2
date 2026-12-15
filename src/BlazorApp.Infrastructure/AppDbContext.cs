using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BlazorApp.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserBranchAuthorization> UserBranchAuthorizations => Set<UserBranchAuthorization>();
    public DbSet<CarLabRequest> CarLabRequests => Set<CarLabRequest>();
    public DbSet<ApprovalDecision> ApprovalDecisions => Set<ApprovalDecision>();
    public DbSet<InspectionItem> InspectionItems => Set<InspectionItem>();
    public DbSet<InspectionResult> InspectionResults => Set<InspectionResult>();
    public DbSet<InspectionResultHeader> InspectionResultHeaders => Set<InspectionResultHeader>();
    public DbSet<AppLog> AppLogs => Set<AppLog>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<WorkerLog> WorkerLogs => Set<WorkerLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<CustomsSendLog> CustomsSendLogs => Set<CustomsSendLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
