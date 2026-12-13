using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlazorApp.Infrastructure.Configurations;

public class BranchConfig : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.NameAr).HasMaxLength(100);
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.HasData(
            new Branch { Id = 1, NameAr = "الرياض", NameEn = "Riyadh" },
            new Branch { Id = 3, NameAr = "جدة", NameEn = "Jeddah" },
            new Branch { Id = 4, NameAr = "الشرقية", NameEn = "Eastern" },
            new Branch { Id = 5, NameAr = "الحديثة", NameEn = "Al-Haditha" },
            new Branch { Id = 6, NameAr = "تبوك", NameEn = "Tabuk" },
            new Branch { Id = 7, NameAr = "جيزان", NameEn = "Jazan" });
    }
}

public class AppUserConfig : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.Property(x => x.UserName).HasMaxLength(250);
        b.Property(x => x.Email).HasMaxLength(256);
        b.HasIndex(x => x.Email).IsUnique();
        b.HasOne(x => x.Branch).WithMany(x => x.Users).HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.CanApprove);
    }
}

public class RoleConfig : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.NameAr).HasMaxLength(100);
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.HasIndex(x => x.Name).IsUnique();
        b.HasData(
            new Role { Id = 1, Name = RoleNames.Viewer,            NameAr = "مطّلع",           NameEn = "Viewer",             CanApprove = false },
            new Role { Id = 2, Name = RoleNames.BranchHead,        NameAr = "رئيس الفرع",      NameEn = "Branch Head",        CanApprove = true },
            new Role { Id = 3, Name = RoleNames.DelegatedApprover, NameAr = "معتمد بالتفويض",  NameEn = "Delegated Approver", CanApprove = true },
            new Role { Id = 4, Name = RoleNames.GeneralSupervisor, NameAr = "المشرف العام",    NameEn = "General Supervisor", CanApprove = true },
            new Role { Id = 5, Name = RoleNames.LogsViewer,        NameAr = "عارض السجلات",    NameEn = "Logs Viewer",        CanApprove = false },
            new Role { Id = 6, Name = RoleNames.UserAdmin,         NameAr = "مدير المستخدمين والصلاحيات", NameEn = "User Administrator", CanApprove = false },
            new Role { Id = 7, Name = RoleNames.UserStatsViewer,   NameAr = "عارض إحصائيات المستخدمين", NameEn = "User Statistics Viewer", CanApprove = false });
    }
}

public class UserRoleConfig : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> b)
    {
        b.HasKey(x => new { x.UserId, x.RoleId });
        b.HasOne(x => x.User).WithMany(x => x.Roles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Role).WithMany(x => x.Users).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class UserBranchAuthorizationConfig : IEntityTypeConfiguration<UserBranchAuthorization>
{
    public void Configure(EntityTypeBuilder<UserBranchAuthorization> b)
    {
        b.HasKey(x => new { x.UserId, x.BranchId });
        b.HasOne(x => x.User).WithMany(x => x.AuthorizedBranches).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CarLabRequestConfig : IEntityTypeConfiguration<CarLabRequest>
{
    public void Configure(EntityTypeBuilder<CarLabRequest> b)
    {
        b.Property(x => x.CertificateNo).HasMaxLength(30);
        b.Property(x => x.ChassisNo).HasMaxLength(30);
        b.Property(x => x.DocRefNo).HasMaxLength(30);
        b.Property(x => x.RequestNo).HasMaxLength(30);
        b.Property(x => x.ApplicationNo).HasMaxLength(30);
        b.Property(x => x.ImporterName).HasMaxLength(250);
        b.Property(x => x.BusinessId).HasMaxLength(30);
        b.Property(x => x.MobileNo).HasMaxLength(20);
        b.Property(x => x.VehicleCardNo).HasMaxLength(30);
        b.Property(x => x.Remarks).HasMaxLength(1000);
        b.Property(x => x.BrandName).HasMaxLength(100);
        b.Property(x => x.ModelName).HasMaxLength(100);
        b.Property(x => x.ColorName).HasMaxLength(50);
        b.Property(x => x.VehicleType).HasMaxLength(50);
        b.Property(x => x.RepairFaultType).HasMaxLength(200);
        b.Property(x => x.ConditionNotes).HasMaxLength(500);
        b.Property(x => x.MakerCode).HasPrecision(18, 0);
        b.Property(x => x.ModelCode).HasPrecision(18, 0);
        b.Property(x => x.PortCode).HasPrecision(18, 0);
        // The table's own CertificateDate column is an int holding the Hijri date (yyyyMMdd); the app uses the Gregorian one.
        b.Property(x => x.CertificateDate).HasColumnName("CertificateDateGreg");
        b.HasIndex(x => x.CertificateNo).IsUnique();
        b.HasIndex(x => x.ChassisNo);
        b.HasIndex(x => new { x.BranchId, x.ResultStatus });
        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ApprovalDecisionConfig : IEntityTypeConfiguration<ApprovalDecision>
{
    public void Configure(EntityTypeBuilder<ApprovalDecision> b)
    {
        b.Property(x => x.Notes).HasMaxLength(1000);
        // Database default too, so rows inserted outside the app also start as "not sent".
        b.Property(x => x.SentToCustomsStatus).HasDefaultValue(CustomsSendStatus.NotSent);
        b.HasOne(x => x.CarLabRequest).WithMany(x => x.Decisions).HasForeignKey(x => x.CarLabRequestId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.User).WithMany(x => x.Decisions).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CarLabRequestId, x.DecidedUtc });
    }
}

