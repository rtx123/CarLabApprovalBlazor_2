using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InspectionChecklist : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BrandName",
                table: "CarLabRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Category",
                table: "CarLabRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "CertificateExpiryDate",
                table: "CarLabRequests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ColorName",
                table: "CarLabRequests",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Condition",
                table: "CarLabRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConditionNotes",
                table: "CarLabRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DamageTypes",
                table: "CarLabRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ModelName",
                table: "CarLabRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RepairFaultType",
                table: "CarLabRequests",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleType",
                table: "CarLabRequests",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InspectionItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Section = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HasSignalModes = table.Column<bool>(type: "bit", nullable: false),
                    AppliesTo = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InspectionResults",
                columns: table => new
                {
                    CarLabRequestId = table.Column<int>(type: "int", nullable: false),
                    InspectionItemId = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    AudibleOk = table.Column<bool>(type: "bit", nullable: true),
                    VisualOk = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionResults", x => new { x.CarLabRequestId, x.InspectionItemId });
                    table.ForeignKey(
                        name: "FK_InspectionResults_CarLabRequests_CarLabRequestId",
                        column: x => x.CarLabRequestId,
                        principalTable: "CarLabRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InspectionResults_InspectionItems_InspectionItemId",
                        column: x => x.InspectionItemId,
                        principalTable: "InspectionItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "InspectionItems",
                columns: new[] { "Id", "AppliesTo", "HasSignalModes", "NameAr", "NameEn", "Section", "SortOrder" },
                values: new object[,]
                {
                    { 101, null, false, "نظام المقود في الجهة اليسرى وغير معدّل", "Steering on the left, unmodified", 1, 1 },
                    { 102, null, false, "الحماية ضد السرقة (إلزامية من موديل 2001 فما بعد)", "Anti-theft protection (mandatory from 2001 models)", 1, 2 },
                    { 103, null, false, "مرآة الرؤية الخلفية", "Rear-view mirror", 1, 3 },
                    { 104, null, false, "المنبّه", "Horn", 1, 4 },
                    { 105, null, false, "كابح الطوارئ", "Emergency brake", 1, 5 },
                    { 106, null, false, "المقاعد الأمامية ووسائد الرأس", "Front seats and head restraints", 1, 6 },
                    { 107, null, false, "أحزمة الأمان: ثلاثية للأمامية، ثنائية أو ثلاثية للبقية", "Seat belts: 3-point front, 2- or 3-point others", 1, 7 },
                    { 108, null, false, "وسائل الأمان والسلامة والوسائد الهوائية", "Safety equipment and airbags", 1, 8 },
                    { 109, null, false, "طفاية حريق", "Fire extinguisher", 1, 9 },
                    { 110, null, false, "عداد السرعة (كم/ساعة)", "Speedometer (km/h)", 1, 10 },
                    { 111, null, false, "نوع الوقود: ديزل / بنزين خالٍ من الرصاص", "Fuel type: diesel / unleaded petrol", 1, 11 },
                    { 112, null, false, "نوع تبريد المحرك", "Engine cooling type", 1, 12 },
                    { 113, null, false, "البطارية: تحذير باللغة الإنجليزية", "Battery: English warning label", 1, 13 },
                    { 114, null, false, "عمود قيادة ماص للصدمات", "Energy-absorbing steering column", 1, 14 },
                    { 115, null, false, "نظام التعليق والتوجيه (الأمامي)", "Suspension and steering (front)", 1, 15 },
                    { 116, null, false, "نظام التعليق والتوجيه (الخلفي)", "Suspension and steering (rear)", 1, 16 },
                    { 201, null, true, "زيت الفرامل", "Brake fluid", 2, 1 },
                    { 202, null, true, "فرامل الطوارئ", "Parking brake", 2, 2 },
                    { 203, null, true, "زيت المحرك", "Engine oil", 2, 3 },
                    { 204, null, true, "حزام الأمان", "Seat belt", 2, 4 },
                    { 205, null, true, "الوسائد الهوائية", "Airbags", 2, 5 },
                    { 301, null, false, "نظام الفرامل", "Brake system", 3, 1 },
                    { 302, null, false, "مساحات الزجاج الأمامي", "Windscreen wipers", 3, 2 },
                    { 303, null, false, "المرايا الجانبية (يمين ويسار)", "Side mirrors (left and right)", 3, 3 },
                    { 304, null, false, "الزجاج الأمامي رقائقي", "Laminated windscreen", 3, 4 },
                    { 305, null, false, "تظليل الأمامي والجانبي الأمامي بحد أعلى 30%", "Front and front-side tint, 30% max", 3, 5 },
                    { 306, null, false, "تظليل الجانبي الخلفي والخلفي بحد أعلى 50%", "Rear-side and rear tint, 50% max", 3, 6 },
                    { 307, null, false, "الإطارات والاحتياطي (المقلّص مقبول، سي مرفوض)", "Tyres incl. spare (space-saver accepted, C rejected)", 3, 7 },
                    { 308, null, false, "الصدمات المعدنية مغطاة بالمطاط", "Metal bumpers covered with rubber", 3, 8 },
                    { 309, null, false, "حالة الدهان", "Paint condition", 3, 9 },
                    { 310, null, false, "حالة الهيكل", "Body condition", 3, 10 },
                    { 311, null, false, "حالة الشاصي", "Chassis condition", 3, 11 },
                    { 401, null, false, "الضوء المنخفض", "Low beam", 4, 1 },
                    { 402, null, false, "النور العالي", "High beam", 4, 2 },
                    { 403, null, false, "نور الوقوف", "Parking light", 4, 3 },
                    { 404, null, false, "تنبيه الرجوع للخلف", "Reversing light", 4, 4 },
                    { 405, null, false, "إشارة الدوران", "Turn signals", 4, 5 },
                    { 406, null, false, "إشارة الفرامل", "Brake light", 4, 6 },
                    { 407, null, false, "إشارة التحذير", "Hazard lights", 4, 7 },
                    { 408, null, false, "إضاءة لوحة الأرقام الخلفية", "Rear plate light", 4, 8 },
                    { 501, null, false, "أول أكسيد الكربون CO% (البنزين فقط)", "Carbon monoxide CO% (petrol only)", 5, 1 },
                    { 502, null, false, "الهيدروكربونات HC% (البنزين فقط)", "Hydrocarbons HC% (petrol only)", 5, 2 },
                    { 503, null, false, "تهريب الزيوت", "Oil leaks", 5, 3 },
                    { 601, 1, false, "سيارات الركوب: لا تقل عن 180 كم/ساعة (S)", "Passenger cars: at least 180 km/h (S)", 6, 1 },
                    { 602, 2, false, "الشاحنات الخفيفة: لا تقل عن 130 كم/ساعة (M)", "Light trucks: at least 130 km/h (M)", 6, 2 },
                    { 603, 3, false, "الشاحنات الثقيلة: لا تقل عن 110 كم/ساعة (K)", "Heavy trucks: at least 110 km/h (K)", 6, 3 },
                    { 604, 4, false, "الحافلات: لا تقل عن 130 كم/ساعة (M)", "Buses: at least 130 km/h (M)", 6, 4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionItems_Section_SortOrder",
                table: "InspectionItems",
                columns: new[] { "Section", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionResults_InspectionItemId",
                table: "InspectionResults",
                column: "InspectionItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionResults");

            migrationBuilder.DropTable(
                name: "InspectionItems");

            migrationBuilder.DropColumn(
                name: "BrandName",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "CertificateExpiryDate",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "ColorName",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "Condition",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "ConditionNotes",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "DamageTypes",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "ModelName",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "RepairFaultType",
                table: "CarLabRequests");

            migrationBuilder.DropColumn(
                name: "VehicleType",
                table: "CarLabRequests");
        }
    }
}
