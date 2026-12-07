using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CertificateDateGregColumn : Migration
    {
        // Some databases were already changed by hand (CertificateDate became CertificateDateGreg and a new int
        // CertificateDate holds the Hijri date), so both directions only rename when the target name is free.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'dbo.CarLabRequests', N'CertificateDateGreg') IS NULL
                    EXEC sp_rename N'dbo.CarLabRequests.CertificateDate', N'CertificateDateGreg', N'COLUMN';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'dbo.CarLabRequests', N'CertificateDate') IS NULL
                    EXEC sp_rename N'dbo.CarLabRequests.CertificateDateGreg', N'CertificateDate', N'COLUMN';
                """);
        }
    }
}
