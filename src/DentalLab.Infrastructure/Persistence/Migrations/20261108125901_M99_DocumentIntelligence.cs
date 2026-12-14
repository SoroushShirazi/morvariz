using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M99_DocumentIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "documents");

            migrationBuilder.CreateTable(
                name: "DocumentClassificationReviews",
                schema: "documents",
                columns: table => new
                {
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposedFamily = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ProposedSubtype = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Decision = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    FinalFamily = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FinalSubtype = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentClassificationReviews", x => x.ReviewId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentMetadataCandidates",
                schema: "documents",
                columns: table => new
                {
                    CandidateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OriginalValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NormalizedValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    SourceText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PageNumber = table.Column<int>(type: "int", nullable: true),
                    Method = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SourceKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentMetadataCandidates", x => x.CandidateId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentProcessingRuns",
                schema: "documents",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Engine = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    EngineVersion = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    PolicyVersion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    BlockCount = table.Column<int>(type: "int", nullable: false),
                    CharCount = table.Column<int>(type: "int", nullable: false),
                    ResultCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ErrorCategory = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TriggeredByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RetryOfRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentProcessingRuns", x => x.RunId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentProfiles",
                schema: "documents",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Family = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Subtype = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ClassificationSource = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProcessingState = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VerificationState = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DeclaredRevision = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ManufacturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManufacturerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProductName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LanguageCode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    LanguageBasis = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    BlockCount = table.Column<int>(type: "int", nullable: false),
                    ExtractedCharCount = table.Column<int>(type: "int", nullable: false),
                    ExtractionMethod = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ProcessingVersion = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CurrentRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QualityStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    SummaryText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SummaryMethod = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    FailureCategory = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    FailureDetail = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    SupersededByDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentProfiles", x => x.DocumentId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentQualityChecks",
                schema: "documents",
                columns: table => new
                {
                    CheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentQualityChecks", x => x.CheckId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentRelationships",
                schema: "documents",
                columns: table => new
                {
                    RelationshipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    TargetKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Confidence = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    EvidenceText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EvidencePage = table.Column<int>(type: "int", nullable: true),
                    Method = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    ConfirmedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentRelationships", x => x.RelationshipId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentTextBlocks",
                schema: "documents",
                columns: table => new
                {
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PageNumber = table.Column<int>(type: "int", nullable: false),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SectionTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CharCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentTextBlocks", x => x.BlockId);
                });

            migrationBuilder.CreateTable(
                name: "DocumentVerifications",
                schema: "documents",
                columns: table => new
                {
                    VerificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DeclaredRevision = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Decision = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentVerifications", x => x.VerificationId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentClassificationReview_Org_Document_Time",
                schema: "documents",
                table: "DocumentClassificationReviews",
                columns: new[] { "OrgId", "DocumentId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCandidate_Org_Document_Field",
                schema: "documents",
                table: "DocumentMetadataCandidates",
                columns: new[] { "OrgId", "DocumentId", "FieldKey" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCandidate_Org_Document_Status",
                schema: "documents",
                table: "DocumentMetadataCandidates",
                columns: new[] { "OrgId", "DocumentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentRun_Org_State_Created",
                schema: "documents",
                table: "DocumentProcessingRuns",
                columns: new[] { "OrgId", "State", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_DocumentRun_Org_Document_Attempt",
                schema: "documents",
                table: "DocumentProcessingRuns",
                columns: new[] { "OrgId", "DocumentId", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_ContentHash",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "ContentHash" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Created",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_DocumentNumber",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "DocumentNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Family",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "Family" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Manufacturer",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "ManufacturerId" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Processing",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "ProcessingState" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Product",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentProfile_Org_Verification",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "VerificationState" });

            migrationBuilder.CreateIndex(
                name: "UX_DocumentProfile_Org_Asset",
                schema: "documents",
                table: "DocumentProfiles",
                columns: new[] { "OrgId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_DocumentQuality_Org_Document_Run_Check",
                schema: "documents",
                table: "DocumentQualityChecks",
                columns: new[] { "OrgId", "DocumentId", "RunId", "CheckKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentRelationship_Org_Target",
                schema: "documents",
                table: "DocumentRelationships",
                columns: new[] { "OrgId", "TargetKind", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "UX_DocumentRelationship_Org_Document_Target",
                schema: "documents",
                table: "DocumentRelationships",
                columns: new[] { "OrgId", "DocumentId", "RelationshipType", "TargetKind", "TargetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentBlock_Org_Document_Run_Page_Ordinal",
                schema: "documents",
                table: "DocumentTextBlocks",
                columns: new[] { "OrgId", "DocumentId", "RunId", "PageNumber", "Ordinal" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentVerification_Org_Document_Time",
                schema: "documents",
                table: "DocumentVerifications",
                columns: new[] { "OrgId", "DocumentId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentClassificationReviews",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentMetadataCandidates",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentProcessingRuns",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentProfiles",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentQualityChecks",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentRelationships",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentTextBlocks",
                schema: "documents");

            migrationBuilder.DropTable(
                name: "DocumentVerifications",
                schema: "documents");
        }
    }
}
