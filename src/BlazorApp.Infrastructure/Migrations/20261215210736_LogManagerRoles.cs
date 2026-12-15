using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LogManagerRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "Name", "NameAr", "NameEn" },
                values: new object[] { "LogManager", "مدير السجلات", "Log Manager" });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CanApprove", "Name", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { 9, false, "LogUserMap", "السجلات: خريطة المستخدمين", "Logs: User Map" },
                    { 10, false, "LogUserActivity", "السجلات: نشاط المستخدمين", "Logs: User Activity" },
                    { 11, false, "LogAppLogs", "السجلات: سجلات التطبيق", "Logs: App Logs" },
                    { 12, false, "LogWorkerLogs", "السجلات: سجلات الخدمة", "Logs: Worker Logs" },
                    { 13, false, "LogActiveUsers", "السجلات: المستخدمون المتصلون", "Logs: Active Users" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "Name", "NameAr", "NameEn" },
                values: new object[] { "LogsViewer", "عارض السجلات", "Logs Viewer" });
        }
    }
}
