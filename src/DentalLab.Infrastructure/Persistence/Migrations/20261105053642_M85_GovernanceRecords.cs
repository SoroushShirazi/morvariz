using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M85_GovernanceRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "governance");

            migrationBuilder.CreateTable(
                name: "ChangeRecords",
                schema: "governance",
                columns: table => new
                {
                    ChangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Identifier = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AffectedRecords = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Impact = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Decision = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ImplementedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Verification = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RollbackPlan = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeRecords", x => x.ChangeId);
                });

            migrationBuilder.CreateTable(
                name: "DataRequests",
                schema: "governance",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IdentityVerified = table.Column<bool>(type: "bit", nullable: false),
                    Sources = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Review = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Response = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataRequests", x => x.RequestId);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceScopes",
                schema: "governance",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperatingJurisdictions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DestinationJurisdictions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManufacturingLocation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LegalManufacturerStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LegalManufacturerNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceScopes", x => x.ScopeId);
                });

            migrationBuilder.CreateTable(
                name: "InternalReviews",
                schema: "governance",
                columns: table => new
                {
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EvidenceRequested = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EvidenceReviewed = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Findings = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Actions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Conclusion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FollowUp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternalReviews", x => x.ReviewId);
                });

            migrationBuilder.CreateTable(
                name: "PrivacyDataItems",
                schema: "governance",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Recipients = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ExternalTransfers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Sensitive = table.Column<bool>(type: "bit", nullable: false),
                    RetentionPolicyRef = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LegalBasisRef = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivacyDataItems", x => x.ItemId);
                });

            migrationBuilder.CreateTable(
                name: "RegulatorySources",
                schema: "governance",
                columns: table => new
                {
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Publisher = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RevisionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    RetrievedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Jurisdiction = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Applicability = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Section = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Interpretation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegulatorySources", x => x.SourceId);
                });

            migrationBuilder.CreateTable(
                name: "RetentionPolicies",
                schema: "governance",
                columns: table => new
                {
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordKind = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BusinessRetention = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LegalHold = table.Column<bool>(type: "bit", nullable: false),
                    Archival = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeletionEligibility = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAt = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionPolicies", x => x.PolicyId);
                });

            migrationBuilder.CreateTable(
                name: "RiskEntries",
                schema: "governance",
                columns: table => new
                {
                    RiskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Identifier = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AffectedProcess = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AffectedResources = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Consequence = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExistingControls = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssessmentMethod = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Mitigation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Residual = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RiskEntries", x => x.RiskId);
                });

            migrationBuilder.CreateTable(
                name: "SecurityControls",
                schema: "governance",
                columns: table => new
                {
                    ControlId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Area = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Implementation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Evidence = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerificationMethod = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    KnownGap = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityControls", x => x.ControlId);
                });

            migrationBuilder.CreateTable(
                name: "SecurityIncidents",
                schema: "governance",
                columns: table => new
                {
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DiscoveredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReportedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AffectedSystem = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Evidence = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Scope = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Impact = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Containment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Investigation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LessonsLearned = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityIncidents", x => x.IncidentId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Change_Org_Status",
                schema: "governance",
                table: "ChangeRecords",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Change_Org_Identifier",
                schema: "governance",
                table: "ChangeRecords",
                columns: new[] { "OrgId", "Identifier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataReq_Org_Status",
                schema: "governance",
                table: "DataRequests",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_GovScope_Org",
                schema: "governance",
                table: "GovernanceScopes",
                column: "OrgId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntReview_Org_Status",
                schema: "governance",
                table: "InternalReviews",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Privacy_Org_Category",
                schema: "governance",
                table: "PrivacyDataItems",
                columns: new[] { "OrgId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_RegSource_Org_Subject",
                schema: "governance",
                table: "RegulatorySources",
                columns: new[] { "OrgId", "Subject" });

            migrationBuilder.CreateIndex(
                name: "IX_Retention_Org_Kind",
                schema: "governance",
                table: "RetentionPolicies",
                columns: new[] { "OrgId", "RecordKind" });

            migrationBuilder.CreateIndex(
                name: "IX_Risk_Org_Status",
                schema: "governance",
                table: "RiskEntries",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Risk_Org_Identifier",
                schema: "governance",
                table: "RiskEntries",
                columns: new[] { "OrgId", "Identifier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecControl_Org_Area",
                schema: "governance",
                table: "SecurityControls",
                columns: new[] { "OrgId", "Area" });

            migrationBuilder.CreateIndex(
                name: "IX_Incident_Org_Status",
                schema: "governance",
                table: "SecurityIncidents",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Incident_Org_Reference",
                schema: "governance",
                table: "SecurityIncidents",
                columns: new[] { "OrgId", "Reference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeRecords",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "DataRequests",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "GovernanceScopes",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "InternalReviews",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "PrivacyDataItems",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "RegulatorySources",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "RetentionPolicies",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "RiskEntries",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "SecurityControls",
                schema: "governance");

            migrationBuilder.DropTable(
                name: "SecurityIncidents",
                schema: "governance");
        }
    }
}
