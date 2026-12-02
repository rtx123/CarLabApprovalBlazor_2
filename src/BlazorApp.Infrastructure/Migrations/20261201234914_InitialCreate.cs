using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Branches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VehicleCcrs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CcrNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CcrIssueDate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Vin = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ModelYear = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ManufacturerNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ManufacturerNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BrandNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BrandNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModelNameEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModelNameAr = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BodyStyleEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TransmissionEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuelTypeEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginCountryEn = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EngineSize = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EnginePower = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CylinderCount = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuelEconomy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CurbWeight = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxCarWeight = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuelEconomyCompliance = table.Column<bool>(type: "bit", nullable: true),
                    CarModelCompliance = table.Column<bool>(type: "bit", nullable: true),
                    IsLimitedEdition = table.Column<bool>(type: "bit", nullable: true),
                    IsPassed = table.Column<bool>(type: "bit", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecordedOn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleCcrs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CarLabRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CertificateNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DocRefNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ChassisNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RequestNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ApplicationNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ApplicationYear = table.Column<short>(type: "smallint", nullable: true),
                    CarSerialNo = table.Column<short>(type: "smallint", nullable: true),
                    ImporterName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    BusinessId = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    MobileNo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    VehicleCardNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    VehicleCardDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MakerCode = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    ModelCode = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    ManufactureYear = table.Column<short>(type: "smallint", nullable: true),
                    ColorCode = table.Column<short>(type: "smallint", nullable: true),
                    VehicleStatus = table.Column<short>(type: "smallint", nullable: true),
                    ImportTypeCode = table.Column<short>(type: "smallint", nullable: true),
                    PortCode = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    DeclarationNo = table.Column<long>(type: "bigint", nullable: true),
                    DeclarationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SampleNo = table.Column<int>(type: "int", nullable: true),
                    ResultStatus = table.Column<int>(type: "int", nullable: false),
                    ResultAttachment = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RequestDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CertificateDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarLabRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarLabRequests_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    IsHead = table.Column<bool>(type: "bit", nullable: false),
                    IsDelegated = table.Column<bool>(type: "bit", nullable: false),
                    DigitalSignature = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalDecisions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarLabRequestId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DecidedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalDecisions_CarLabRequests_CarLabRequestId",
                        column: x => x.CarLabRequestId,
                        principalTable: "CarLabRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApprovalDecisions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserBranchAuthorizations",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBranchAuthorizations", x => new { x.UserId, x.BranchId });
                    table.ForeignKey(
                        name: "FK_UserBranchAuthorizations_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserBranchAuthorizations_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Branches",
                columns: new[] { "Id", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { 1, "الرياض", "Riyadh" },
                    { 3, "جدة", "Jeddah" },
                    { 4, "الشرقية", "Eastern" },
                    { 5, "الحديثة", "Al-Haditha" },
                    { 6, "تبوك", "Tabuk" },
                    { 7, "جيزان", "Jazan" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalDecisions_CarLabRequestId_DecidedUtc",
                table: "ApprovalDecisions",
                columns: new[] { "CarLabRequestId", "DecidedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalDecisions_UserId",
                table: "ApprovalDecisions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_CarLabRequests_BranchId_ResultStatus",
                table: "CarLabRequests",
                columns: new[] { "BranchId", "ResultStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_CarLabRequests_CertificateNo",
                table: "CarLabRequests",
                column: "CertificateNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarLabRequests_ChassisNo",
                table: "CarLabRequests",
                column: "ChassisNo");

            migrationBuilder.CreateIndex(
                name: "IX_UserBranchAuthorizations_BranchId",
                table: "UserBranchAuthorizations",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_BranchId",
                table: "Users",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VehicleCcrs_Vin",
                table: "VehicleCcrs",
                column: "Vin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalDecisions");

            migrationBuilder.DropTable(
                name: "UserBranchAuthorizations");

            migrationBuilder.DropTable(
                name: "VehicleCcrs");

            migrationBuilder.DropTable(
                name: "CarLabRequests");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Branches");
        }
    }
}
