using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BranchAuthorizationCanApprove : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanApprove",
                table: "UserBranchAuthorizations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Existing authorizations were approval branches (approving was gated only by the role), so keep that.
            migrationBuilder.Sql("UPDATE [UserBranchAuthorizations] SET [CanApprove] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanApprove",
                table: "UserBranchAuthorizations");
        }
    }
}
