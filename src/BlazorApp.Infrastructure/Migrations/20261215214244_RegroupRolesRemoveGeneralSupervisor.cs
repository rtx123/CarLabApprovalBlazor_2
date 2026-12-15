using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RegroupRolesRemoveGeneralSupervisor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[] { 7, false, "UserStatsViewer", "عارض إحصائيات المستخدمين", "User Statistics Viewer" });

            // GeneralSupervisor (Id 4) is gone: keep each holder's access by granting what it covered
            // = approve (BranchHead, 2) + users page (UserAdmin, 6) + users dashboard stats (UserStatsViewer, 7).
            foreach (var roleId in new[] { 2, 6, 7 })
                migrationBuilder.Sql($@"INSERT INTO [UserRoles] ([UserId], [RoleId])
SELECT ur.[UserId], {roleId} FROM [UserRoles] ur
WHERE ur.[RoleId] = 4 AND NOT EXISTS (SELECT 1 FROM [UserRoles] x WHERE x.[UserId] = ur.[UserId] AND x.[RoleId] = {roleId})");

            // UserRoles -> Roles is Restrict, so drop the assignments first.
            migrationBuilder.Sql("DELETE FROM [UserRoles] WHERE [RoleId] = 4");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 4);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Holders of the old combination are not restored to GeneralSupervisor (their roles stay as granted).
            migrationBuilder.Sql("DELETE FROM [UserRoles] WHERE [RoleId] = 7");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[] { 4, true, "GeneralSupervisor", "المشرف العام", "General Supervisor" });
        }
    }
}
