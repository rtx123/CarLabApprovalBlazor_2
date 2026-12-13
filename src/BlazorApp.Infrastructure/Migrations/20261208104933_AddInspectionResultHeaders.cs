using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInspectionResultHeaders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The table already exists in the lab database (created by hand), so only create it when it is missing.
            // Same definition as the existing table: CarLabRequestId is the primary key and foreign key, no cascade.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[InspectionResultHeaders]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[InspectionResultHeaders](
        [CarLabRequestId] [int] NOT NULL,
        [ApplicationNo] [nvarchar](30) NULL,
        [ApplicationYear] [smallint] NULL,
        [CustomsLetterDate] [date] NULL,
        [ApplicationDate] [date] NULL,
        [SadadBillNo] [nvarchar](30) NULL,
        [OwnerName] [nvarchar](250) NULL,
        [ProdYear] [smallint] NULL,
        [ChassisNo] [nvarchar](30) NULL,
        [ColorName] [nvarchar](50) NULL,
        [ConformityCarNo] [nvarchar](30) NULL,
        [BrandName] [nvarchar](100) NULL,
        [ModelName] [nvarchar](100) NULL,
        [ConformityCarDate] [date] NULL,
        [ExpiryDate] [date] NULL,
        [CarType] [nvarchar](50) NULL,
        CONSTRAINT [PK_InspectionResultHeaders] PRIMARY KEY CLUSTERED ([CarLabRequestId] ASC)
    );

    ALTER TABLE [dbo].[InspectionResultHeaders] WITH CHECK ADD CONSTRAINT [FK_InspectionResultHeaders_CarLabRequests]
        FOREIGN KEY([CarLabRequestId]) REFERENCES [dbo].[CarLabRequests] ([Id]);
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionResultHeaders");
        }
    }
}
