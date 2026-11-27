using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M90_RestorationDesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Tooth",
                schema: "cases",
                table: "DesignRevisionRequests",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RestorationDesignRevisions",
                schema: "cases",
                columns: table => new
                {
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DesignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Constraints = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    HandoffNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAssetVersion = table.Column<int>(type: "int", nullable: true),
                    ChangeSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestorationDesignRevisions", x => x.RevisionId);
                });

            migrationBuilder.CreateTable(
                name: "RestorationDesigns",
                schema: "cases",
                columns: table => new
                {
                    DesignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Constraints = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    HandoffNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAssetVersion = table.Column<int>(type: "int", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestorationDesigns", x => x.DesignId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RestorationDesignRevision_Org_Case_Time",
                schema: "cases",
                table: "RestorationDesignRevisions",
                columns: new[] { "OrgId", "CaseId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_RestorationDesignRevision_Org_Design_Number",
                schema: "cases",
                table: "RestorationDesignRevisions",
                columns: new[] { "OrgId", "DesignId", "RevisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_RestorationDesign_Org_Case",
                schema: "cases",
                table: "RestorationDesigns",
                columns: new[] { "OrgId", "CaseId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RestorationDesignRevisions",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "RestorationDesigns",
                schema: "cases");

            migrationBuilder.DropColumn(
                name: "Tooth",
                schema: "cases",
                table: "DesignRevisionRequests");
        }
    }
}
