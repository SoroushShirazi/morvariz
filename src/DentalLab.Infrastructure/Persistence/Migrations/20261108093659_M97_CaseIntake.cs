using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M97_CaseIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CaseIntakeCandidates",
                schema: "cases",
                columns: table => new
                {
                    CandidateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SourceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceText = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OriginalValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NormalizedValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ProposedValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseIntakeCandidates", x => x.CandidateId);
                });

            migrationBuilder.CreateTable(
                name: "CaseIntakeClarifications",
                schema: "cases",
                columns: table => new
                {
                    ClarificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKeys = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Question = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Response = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AskedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AskedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AnsweredByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AnsweredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseIntakeClarifications", x => x.ClarificationId);
                });

            migrationBuilder.CreateTable(
                name: "CaseIntakeDocuments",
                schema: "cases",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ProcessingStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ExtractionMethod = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExtractedText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseIntakeDocuments", x => x.DocumentId);
                });

            migrationBuilder.CreateTable(
                name: "CaseIntakeReviews",
                schema: "cases",
                columns: table => new
                {
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    LastProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseIntakeReviews", x => x.CaseId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeCandidate_Org_Case_Time",
                schema: "cases",
                table: "CaseIntakeCandidates",
                columns: new[] { "OrgId", "CaseId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeClarification_Org_Case_Time",
                schema: "cases",
                table: "CaseIntakeClarifications",
                columns: new[] { "OrgId", "CaseId", "AskedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IntakeDocument_Org_Case",
                schema: "cases",
                table: "CaseIntakeDocuments",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "UX_IntakeDocument_Org_Case_Asset",
                schema: "cases",
                table: "CaseIntakeDocuments",
                columns: new[] { "OrgId", "CaseId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntakeReview_Org_Status",
                schema: "cases",
                table: "CaseIntakeReviews",
                columns: new[] { "OrgId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseIntakeCandidates",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "CaseIntakeClarifications",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "CaseIntakeDocuments",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "CaseIntakeReviews",
                schema: "cases");
        }
    }
}
