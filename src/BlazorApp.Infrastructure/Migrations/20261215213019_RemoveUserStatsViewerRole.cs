using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUserStatsViewerRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // UserRoles -> Roles is Restrict, so drop the assignments first.
            migrationBuilder.Sql("DELETE FROM [UserRoles] WHERE [RoleId] = 7");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 7);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[] { 7, false, "UserStatsViewer", "عارض إحصائيات المستخدمين", "User Statistics Viewer" });
        }
    }
}
