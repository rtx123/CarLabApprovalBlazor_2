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
            new Role { Id = 2, Name = RoleNames.Approval,          NameAr = "اعتماد الطلبات",  NameEn = "Approval",           CanApprove = true },
            new Role { Id = 5, Name = RoleNames.LogManager,        NameAr = "مدير السجلات",    NameEn = "Log Manager",        CanApprove = false },
            new Role { Id = 6, Name = RoleNames.UserAdmin,         NameAr = "مدير المستخدمين والصلاحيات", NameEn = "User Administrator", CanApprove = false },
            new Role { Id = 7, Name = RoleNames.UserStatsViewer,   NameAr = "عارض إحصائيات المستخدمين", NameEn = "User Statistics Viewer", CanApprove = false },
            new Role { Id = 8, Name = RoleNames.GeneralSearch,     NameAr = "البحث العام",     NameEn = "General Search",     CanApprove = false },
            new Role { Id = 9,  Name = RoleNames.LogUserMap,      NameAr = "السجلات: خريطة المستخدمين", NameEn = "Logs: User Map",       CanApprove = false },
            new Role { Id = 10, Name = RoleNames.LogUserActivity, NameAr = "السجلات: نشاط المستخدمين",  NameEn = "Logs: User Activity",  CanApprove = false },
            new Role { Id = 11, Name = RoleNames.LogAppLogs,      NameAr = "السجلات: سجلات التطبيق",    NameEn = "Logs: App Logs",       CanApprove = false },
            new Role { Id = 12, Name = RoleNames.LogWorkerLogs,   NameAr = "السجلات: سجلات الخدمة",     NameEn = "Logs: Worker Logs",    CanApprove = false },
            new Role { Id = 13, Name = RoleNames.LogActiveUsers,  NameAr = "السجلات: المستخدمون المتصلون", NameEn = "Logs: Active Users", CanApprove = false },
            new Role { Id = 14, Name = RoleNames.DashboardManager, NameAr = "مدير لوحة المعلومات", NameEn = "Dashboard Manager", CanApprove = false });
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


public class CustomsSendLogConfig : IEntityTypeConfiguration<CustomsSendLog>
{
    public void Configure(EntityTypeBuilder<CustomsSendLog> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.CertificateNo).HasMaxLength(50);
        b.Property(x => x.DocRefNo).HasMaxLength(100);
        b.Property(x => x.ChassisNo).HasMaxLength(50);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CertificateNo, x.SentUtc });
    }
}

public class AppSettingConfig : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> b)
    {
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(100);
        b.Property(x => x.Value).HasMaxLength(500);
        b.HasData(
            new AppSetting { Key = "Location:Required", Value = "false" },
            // Statuses passed to the Oracle procedure's PN_REQUESTSTAUS (comma-separated).
            new AppSetting { Key = "Oracle:RequestStatus", Value = "0,1,300,301,302,303,304,305,306,307,308,309,310,311,312,313,314,315,316,317,318,319,320,321,322,323,324,325,326,327,328,329,333"  },
            // Pn_Req_Status passed to the Oracle send-to-customs procedure when resending (the procedure name is Customs:Procedure).
            new AppSetting { Key = "Customs:Status", Value = "131" },
            // Oracle procedure called to resend a result to Customs (Pv_Docrefno, Pv_Chassisno, Pn_Req_Status).
            new AppSetting { Key = "Customs:Procedure", Value = "SASO.Pis_Upd_Lab_Car_Req_Stat_Prc" });
    }
}
