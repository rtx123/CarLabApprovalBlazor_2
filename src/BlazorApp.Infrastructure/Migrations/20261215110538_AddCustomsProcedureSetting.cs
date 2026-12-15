using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomsProcedureSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AppSettings",
                columns: new[] { "Key", "Value" },
                values: new object[] { "Customs:Procedure", "SASO.Pis_Upd_Lab_Car_Req_Stat_Prc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AppSettings",
                keyColumn: "Key",
                keyValue: "Customs:Procedure");
        }
    }
}
