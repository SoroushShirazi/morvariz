using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M144_AdvancedQualityPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QualityInspectionAssignmentHistories",
                schema: "quality",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityInspectionAssignmentHistories", x => x.AssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "QualityInspectionTemplates",
                schema: "quality",
                columns: table => new
                {
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CurrentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityInspectionTemplates", x => x.TemplateId);
                });

            migrationBuilder.CreateTable(
                name: "QualityInspectionTemplateVersions",
                schema: "quality",
                columns: table => new
                {
                    TemplateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SchemaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersededAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SupersededByVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityInspectionTemplateVersions", x => x.TemplateVersionId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanApplicabilityRules",
                schema: "quality",
                columns: table => new
                {
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    MatchValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanApplicabilityRules", x => x.RuleId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanHolds",
                schema: "quality",
                columns: table => new
                {
                    HoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NcrId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScopeKind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Trigger = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RequiredAction = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AssignedToMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LegacyHoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReleasedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReleasedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReleaseNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanHolds", x => x.HoldId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanInspectionEvidence",
                schema: "quality",
                columns: table => new
                {
                    EvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UploadedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanInspectionEvidence", x => x.EvidenceId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanInspectionResults",
                schema: "quality",
                columns: table => new
                {
                    ResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    FieldLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FieldType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RawValue = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NumericValue = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    EnteredUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    NormalizedUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    NormalizedValue = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    MinSnapshot = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    MaxSnapshot = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    MinInclusive = table.Column<bool>(type: "bit", nullable: false),
                    MaxInclusive = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Criticality = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    EvaluationJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanInspectionResults", x => x.ResultId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanInspections",
                schema: "quality",
                columns: table => new
                {
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperationKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanVersionNumber = table.Column<int>(type: "int", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateVersionNumber = table.Column<int>(type: "int", nullable: false),
                    StageCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StageName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    StageSequence = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DecisionOutcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DecisionSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DecisionJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResultValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AssignedInspectorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InspectorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    EvidenceNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    DueDateUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ConditionalValidUntilUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ConditionalRestrictions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ConditionalReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OriginalInspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReworkTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NonconformanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanInspections", x => x.InspectionId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanNonconformances",
                schema: "quality",
                columns: table => new
                {
                    NcrId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FailedCriteriaJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Disposition = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DispositionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AssignedToMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReworkTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReinspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanNonconformances", x => x.NcrId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlans",
                schema: "quality",
                columns: table => new
                {
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CurrentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlans", x => x.PlanId);
                });

            migrationBuilder.CreateTable(
                name: "QualityPlanVersions",
                schema: "quality",
                columns: table => new
                {
                    PlanVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    DefinitionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersededAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SupersededByVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersededByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityPlanVersions", x => x.PlanVersionId);
                });

            migrationBuilder.CreateTable(
                name: "QualityProgramSettings",
                schema: "quality",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequirePublishedPlanForAcceptedCases = table.Column<bool>(type: "bit", nullable: false),
                    AllowConditionalAcceptance = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityProgramSettings", x => x.OrgId);
                });

            migrationBuilder.CreateTable(
                name: "QualityStageDependencies",
                schema: "quality",
                columns: table => new
                {
                    DependencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrerequisiteStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityStageDependencies", x => x.DependencyId);
                });

            migrationBuilder.CreateTable(
                name: "QualityStages",
                schema: "quality",
                columns: table => new
                {
                    StageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    ProductCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ProcessKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    RequiresApproval = table.Column<bool>(type: "bit", nullable: false),
                    GateBehavior = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequiredSkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MinProficiencyOrdinal = table.Column<int>(type: "int", nullable: true),
                    RequiredCertificationTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequiredPermission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityStages", x => x.StageId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QualityInspectionAssignment_Org_Inspection_Time",
                schema: "quality",
                table: "QualityInspectionAssignmentHistories",
                columns: new[] { "OrgId", "InspectionId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanTemplate_Org_Status",
                schema: "quality",
                table: "QualityInspectionTemplates",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanTemplate_Org_Code",
                schema: "quality",
                table: "QualityInspectionTemplates",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanTemplateVersion_Org_Template_Number",
                schema: "quality",
                table: "QualityInspectionTemplateVersions",
                columns: new[] { "OrgId", "TemplateId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanRule_Org_Kind",
                schema: "quality",
                table: "QualityPlanApplicabilityRules",
                columns: new[] { "OrgId", "RuleKind" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanRule_Org_Version",
                schema: "quality",
                table: "QualityPlanApplicabilityRules",
                columns: new[] { "OrgId", "PlanVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanHold_Org_Case_Status",
                schema: "quality",
                table: "QualityPlanHolds",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanHold_Org_Inspection",
                schema: "quality",
                table: "QualityPlanHolds",
                columns: new[] { "OrgId", "InspectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanEvidence_Org_Inspection_Time",
                schema: "quality",
                table: "QualityPlanInspectionEvidence",
                columns: new[] { "OrgId", "InspectionId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanInspectionResult_Org_Inspection_Field",
                schema: "quality",
                table: "QualityPlanInspectionResults",
                columns: new[] { "OrgId", "InspectionId", "FieldCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanInspection_Org_Case_Status",
                schema: "quality",
                table: "QualityPlanInspections",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanInspection_Org_Inspector_Status",
                schema: "quality",
                table: "QualityPlanInspections",
                columns: new[] { "OrgId", "AssignedInspectorMembershipId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanInspection_Org_Plan_Stage",
                schema: "quality",
                table: "QualityPlanInspections",
                columns: new[] { "OrgId", "PlanVersionId", "StageCode" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanInspection_Org_Status_Due",
                schema: "quality",
                table: "QualityPlanInspections",
                columns: new[] { "OrgId", "Status", "DueDateUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanInspection_Org_OpKey",
                schema: "quality",
                table: "QualityPlanInspections",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanNcr_Org_Case_Status",
                schema: "quality",
                table: "QualityPlanNonconformances",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanNcr_Org_Inspection",
                schema: "quality",
                table: "QualityPlanNonconformances",
                columns: new[] { "OrgId", "InspectionId" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanNcr_Org_OpKey",
                schema: "quality",
                table: "QualityPlanNonconformances",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlan_Org_Status",
                schema: "quality",
                table: "QualityPlans",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlan_Org_Code",
                schema: "quality",
                table: "QualityPlans",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualityPlanVersion_Org_Status_Priority",
                schema: "quality",
                table: "QualityPlanVersions",
                columns: new[] { "OrgId", "Status", "Priority" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityPlanVersion_Org_Plan_Number",
                schema: "quality",
                table: "QualityPlanVersions",
                columns: new[] { "OrgId", "PlanId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QualityStageDependency_Org_Stage_Prereq",
                schema: "quality",
                table: "QualityStageDependencies",
                columns: new[] { "OrgId", "StageId", "PrerequisiteStageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualityStage_Org_Active_Seq",
                schema: "quality",
                table: "QualityStages",
                columns: new[] { "OrgId", "IsActive", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityStage_Org_Code",
                schema: "quality",
                table: "QualityStages",
                columns: new[] { "OrgId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QualityInspectionAssignmentHistories",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityInspectionTemplates",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityInspectionTemplateVersions",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanApplicabilityRules",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanHolds",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanInspectionEvidence",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanInspectionResults",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanInspections",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanNonconformances",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlans",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityPlanVersions",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityProgramSettings",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityStageDependencies",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityStages",
                schema: "quality");
        }
    }
}
