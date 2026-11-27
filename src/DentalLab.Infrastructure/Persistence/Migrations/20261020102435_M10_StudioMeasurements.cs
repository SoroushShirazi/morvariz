using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M10_StudioMeasurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "studio");

            migrationBuilder.CreateTable(
                name: "CaseMeasurements",
                schema: "studio",
                columns: table => new
                {
                    CaseMeasurementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    AX = table.Column<double>(type: "float", nullable: false),
                    AY = table.Column<double>(type: "float", nullable: false),
                    AZ = table.Column<double>(type: "float", nullable: false),
                    BX = table.Column<double>(type: "float", nullable: false),
                    BY = table.Column<double>(type: "float", nullable: false),
                    BZ = table.Column<double>(type: "float", nullable: false),
                    DistanceModelUnits = table.Column<double>(type: "float", nullable: false),
                    ScaleIsMillimetres = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseMeasurements", x => x.CaseMeasurementId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseMeasurement_Org_Case_Asset_Time",
                schema: "studio",
                table: "CaseMeasurements",
                columns: new[] { "OrgId", "CaseId", "AssetId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseMeasurements",
                schema: "studio");
        }
    }
}
