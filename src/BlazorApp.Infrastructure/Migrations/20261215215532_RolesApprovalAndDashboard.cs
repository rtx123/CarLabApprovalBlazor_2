using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RolesApprovalAndDashboard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DelegatedApprover (3) is merged into Approval (2): give its holders Approval, then drop the old assignments.
            migrationBuilder.Sql(@"INSERT INTO [UserRoles] ([UserId], [RoleId])
SELECT ur.[UserId], 2 FROM [UserRoles] ur
WHERE ur.[RoleId] = 3 AND NOT EXISTS (SELECT 1 FROM [UserRoles] x WHERE x.[UserId] = ur.[UserId] AND x.[RoleId] = 2)");
            migrationBuilder.Sql("DELETE FROM [UserRoles] WHERE [RoleId] = 3");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Name", "NameAr", "NameEn" },
                values: new object[] { "Approval", "اعتماد الطلبات", "Approval" });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[] { 14, false, "DashboardManager", "مدير لوحة المعلومات", "Dashboard Manager" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM [UserRoles] WHERE [RoleId] = 14");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Name", "NameAr", "NameEn" },
                values: new object[] { "BranchHead", "رئيس الفرع", "Branch Head" });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[] { 3, true, "DelegatedApprover", "معتمد بالتفويض", "Delegated Approver" });
        }
    }
}
