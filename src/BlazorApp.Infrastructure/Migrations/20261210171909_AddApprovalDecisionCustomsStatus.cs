using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalDecisionCustomsStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CustomSentTime",
                table: "ApprovalDecisions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SentToCustomsStatus",
                table: "ApprovalDecisions",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomSentTime",
                table: "ApprovalDecisions");

            migrationBuilder.DropColumn(
                name: "SentToCustomsStatus",
                table: "ApprovalDecisions");
        }
    }
}
