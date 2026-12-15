using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorApp.Infrastructure.Services;

/// <summary>Development-only sample data so the request list has something to show.</summary>
public static class DevSeeder
{
    /// <summary>Applies migrations; adds the demo users and requests only when <paramref name="demoData"/> is on
    /// (setting <c>Dev:SeedDemoData</c>, off by default).</summary>
    public static async Task SeedAsync(IServiceProvider services, bool demoData)
    {
        var factory = services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
        if (!demoData) return;

        if (await db.Users.AnyAsync())
        {
            await SeedDemoHistoryAsync(db);
            return;
        }

        var head = new AppUser { UserName = "Head (Riyadh + Jeddah)", Email = "head@example.test", BranchId = 1 };
        head.Roles.Add(new UserRole { RoleId = await RoleIdAsync(db, RoleNames.Approval) });
        var staff = new AppUser { UserName = "Staff (view only)", Email = "staff@example.test", BranchId = 1 };
        head.AuthorizedBranches.Add(new UserBranchAuthorization { BranchId = 1 });
        head.AuthorizedBranches.Add(new UserBranchAuthorization { BranchId = 3 });
        staff.AuthorizedBranches.Add(new UserBranchAuthorization { BranchId = 1, CanApprove = false });
        staff.Roles.Add(new UserRole { RoleId = await RoleIdAsync(db, RoleNames.Viewer) });
        db.Users.AddRange(head, staff);

        var importers = new[] { "Al-Salam Trading", "Gulf Motors", "Najd Auto", "Red Sea Imports" };
        var branches = new[] { 1, 3, 4 };
        for (var i = 1; i <= 24; i++)
        {
            var branch = branches[i % branches.Length];
            db.CarLabRequests.Add(new CarLabRequest
            {
                CertificateNo = $"2026/{branch:00}/{100000 + i}",
                ChassisNo = $"WDB96302010{312700 + i}",
                ImporterName = importers[i % importers.Length],
                BranchId = branch,
                ResultStatus = i % 5 == 0 ? ResultStatus.Failed : ResultStatus.Passed,
                PortCode = 10 + i % 4,
                ManufactureYear = (short)(2022 + i % 4),
                CreatedUtc = DateTime.UtcNow.AddHours(-i)
            });
        }
        await db.SaveChangesAsync();
        await SeedDemoHistoryAsync(db);
    }

    private static Task<int> RoleIdAsync(AppDbContext db, string name) =>
        db.Roles.Where(r => r.Name == name).Select(r => r.Id).SingleAsync();

    /// <summary>~140 fake requests over the last 60 days (certificate numbers 2026/xx/2xxxxx, chassis DEMO...)
    /// with mixed decision times, so the dashboard has something realistic to show. Development only.</summary>
    private static async Task SeedDemoHistoryAsync(AppDbContext db)
    {
        if (await db.CarLabRequests.CountAsync() >= 100) return;
        var decider = await db.Users.FirstOrDefaultAsync(u => u.Roles.Any(r => r.Role!.CanApprove));
        if (decider is null) return;

        var rnd = new Random(42);
        var now = DateTime.UtcNow;
        var branches = new[] { 1, 3, 4, 5, 6, 7 };
        var importers = new[] { "Al-Salam Trading", "Gulf Motors", "Najd Auto", "Red Sea Imports", "Eastern Cars", "Tabuk Motors" };

        for (var i = 1; i <= 140; i++)
        {
            var branch = branches[rnd.Next(branches.Length)];
            var created = now.AddHours(-rnd.Next(3, 24 * 60));
            var passed = rnd.NextDouble() < 0.85;

            var req = new CarLabRequest
            {
                CertificateNo = $"2026/{branch:00}/{200000 + i}",
                ChassisNo = $"DEMO{rnd.Next(100000, 999999)}{i:000}",
                ImporterName = importers[rnd.Next(importers.Length)],
                BranchId = branch,
                ResultStatus = passed ? ResultStatus.Passed : ResultStatus.Failed,
                PortCode = 10 + rnd.Next(4),
                ManufactureYear = (short)(2022 + rnd.Next(4)),
                CreatedUtc = created
            };

            // Decision time: most within a day or two, some slow, a few very slow; ~25% still pending.
            var roll = rnd.NextDouble();
            var hours = roll < 0.60 ? 1 + rnd.NextDouble() * 39
                      : roll < 0.85 ? 40 + rnd.NextDouble() * 56
                      : 96 + rnd.NextDouble() * 120;
            var decidedAt = created.AddHours(hours);
            if (rnd.NextDouble() > 0.25 && decidedAt < now)
            {
                req.Decisions.Add(new ApprovalDecision
                {
                    UserId = decider.Id,
                    Decision = rnd.NextDouble() < 0.9 ? ApprovalDecisionType.Approved : ApprovalDecisionType.Rejected,
                    DecidedUtc = decidedAt
                });
            }
            db.CarLabRequests.Add(req);
        }
        await db.SaveChangesAsync();
    }
}
