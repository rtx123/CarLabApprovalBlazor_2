using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SyncInspectionResultDefectRemark : Migration
    {
        /// <inheritdoc />
        // The DefectTypeRemark column (nvarchar(max) NULL) already exists in CarLabsDB (created by the worker's
        // create-inspection-result-header.sql). This migration only brings the model snapshot in line,
        // so no schema change is made. Down is empty so rolling back does not drop worker data.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
