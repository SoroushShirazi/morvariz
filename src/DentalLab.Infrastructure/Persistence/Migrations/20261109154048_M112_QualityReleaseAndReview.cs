using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M112_QualityReleaseAndReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                schema: "cases",
                table: "QualityInspections",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                schema: "cases",
                table: "QualityInspections",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "PendingReview");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAtUtc",
                schema: "cases",
                table: "QualityInspections",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByMembershipId",
                schema: "cases",
                table: "QualityInspections",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "cases",
                table: "QualityInspections",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.CreateTable(
                name: "QualityReleases",
                schema: "quality",
                columns: table => new
                {
                    ReleaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    FinalInspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TemplateRevisionNumber = table.Column<int>(type: "int", nullable: true),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RequestNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RequestSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DecisionSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RestrictedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RestrictedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RestrictionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityReleases", x => x.ReleaseId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QualityInspection_Org_Review_Time",
                schema: "cases",
                table: "QualityInspections",
                columns: new[] { "OrgId", "ReviewStatus", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityRelease_Org_Case_Status",
                schema: "quality",
                table: "QualityReleases",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityRelease_Org_Case_Time",
                schema: "quality",
                table: "QualityReleases",
                columns: new[] { "OrgId", "CaseId", "RequestedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QualityReleases",
                schema: "quality");

            migrationBuilder.DropIndex(
                name: "IX_QualityInspection_Org_Review_Time",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropColumn(
                name: "ReviewedByMembershipId",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "cases",
                table: "QualityInspections");
        }
    }
}
