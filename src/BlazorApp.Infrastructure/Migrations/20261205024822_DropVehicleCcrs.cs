using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DropVehicleCcrs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VehicleCcrs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VehicleCcrs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BodyStyleEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BrandNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BrandNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CarModelCompliance = table.Column<bool>(type: "bit", nullable: true),
                    CcrIssueDate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CcrNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CurbWeight = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CylinderCount = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EnginePower = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EngineSize = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuelEconomy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuelEconomyCompliance = table.Column<bool>(type: "bit", nullable: true),
                    FuelTypeEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsLimitedEdition = table.Column<bool>(type: "bit", nullable: true),
                    IsPassed = table.Column<bool>(type: "bit", nullable: true),
                    ManufacturerNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ManufacturerNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxCarWeight = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModelNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModelNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModelYear = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginCountryEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecordedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TransmissionEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Vin = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleCcrs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VehicleCcrs_Vin",
                table: "VehicleCcrs",
                column: "Vin");
        }
    }
}
