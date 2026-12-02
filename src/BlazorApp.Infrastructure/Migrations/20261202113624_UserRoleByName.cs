using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <summary>Replaces IsHead / IsDelegated with a single Role column stored by name.
    /// Existing users are converted, so nobody loses approval rights.</summary>
    public partial class UserRoleByName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "Users",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Viewer");

            // Head authorized for every branch -> GeneralSupervisor; other heads -> BranchHead; delegates -> DelegatedApprover.
            migrationBuilder.Sql(@"
UPDATE u SET Role = CASE
    WHEN u.IsHead = 1 AND (SELECT COUNT(*) FROM UserBranchAuthorizations a WHERE a.UserId = u.Id)
                          >= (SELECT COUNT(*) FROM Branches) THEN N'GeneralSupervisor'
    WHEN u.IsHead = 1 THEN N'BranchHead'
    WHEN u.IsDelegated = 1 THEN N'DelegatedApprover'
    ELSE N'Viewer' END
FROM Users u;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_Role",
                table: "Users",
                sql: "[Role] IN (N'Viewer', N'BranchHead', N'DelegatedApprover', N'GeneralSupervisor')");

            migrationBuilder.DropColumn(
                name: "IsDelegated",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsHead",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDelegated",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHead",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(@"
UPDATE Users SET
    IsHead      = CASE WHEN Role IN (N'BranchHead', N'GeneralSupervisor') THEN 1 ELSE 0 END,
    IsDelegated = CASE WHEN Role = N'DelegatedApprover' THEN 1 ELSE 0 END;");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_Role",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Role",
                table: "Users");
        }
    }
}
