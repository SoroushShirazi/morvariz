using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M145_CapaRootCauseAnalysis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "capa");

            migrationBuilder.CreateTable(
                name: "CapaActionApprovals",
                schema: "capa",
                columns: table => new
                {
                    ApprovalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ActionStatusSnapshot = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaActionApprovals", x => x.ApprovalId);
                });

            migrationBuilder.CreateTable(
                name: "CapaActionDependencies",
                schema: "capa",
                columns: table => new
                {
                    DependencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DependsOnActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaActionDependencies", x => x.DependencyId);
                });

            migrationBuilder.CreateTable(
                name: "CapaActionHistories",
                schema: "capa",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaActionHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "CapaActions",
                schema: "capa",
                columns: table => new
                {
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RootCauseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ExpectedOutcome = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentOrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetScope = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AffectedRecordIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TargetStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OriginalDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ActualStartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RequiresEvidence = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    BlockedReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BlockedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BlockedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ChangeTargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeTargetReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ChangePlanJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChangeStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChangeVerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ChangeVerifiedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeFailureReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PreventiveCoverageJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaActions", x => x.ActionId);
                });

            migrationBuilder.CreateTable(
                name: "CapaClassifications",
                schema: "capa",
                columns: table => new
                {
                    ClassificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultPriority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaClassifications", x => x.ClassificationId);
                });

            migrationBuilder.CreateTable(
                name: "CapaClosureDecisions",
                schema: "capa",
                columns: table => new
                {
                    DecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RequestSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FinalRiskAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectivenessSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UnresolvedLimitations = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    PostClosureMonitoring = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaClosureDecisions", x => x.DecisionId);
                });

            migrationBuilder.CreateTable(
                name: "CapaCollaborationLinks",
                schema: "capa",
                columns: table => new
                {
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaCollaborationLinks", x => x.LinkId);
                });

            migrationBuilder.CreateTable(
                name: "CapaContainmentActions",
                schema: "capa",
                columns: table => new
                {
                    ContainmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TargetScope = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AffectedRecordIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequiredApproval = table.Column<bool>(type: "bit", nullable: false),
                    IntegrationType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IntegrationTargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedQualityHoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TargetCompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextReviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LastReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReleaseReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReleasedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReleasedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaContainmentActions", x => x.ContainmentId);
                });

            migrationBuilder.CreateTable(
                name: "CapaContributingFactors",
                schema: "capa",
                columns: table => new
                {
                    FactorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RootCauseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    EvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Necessary = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaContributingFactors", x => x.FactorId);
                });

            migrationBuilder.CreateTable(
                name: "CapaDeadlineExtensions",
                schema: "capa",
                columns: table => new
                {
                    ExtensionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RequestedDueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaDeadlineExtensions", x => x.ExtensionId);
                });

            migrationBuilder.CreateTable(
                name: "CapaEffectivenessChecks",
                schema: "capa",
                columns: table => new
                {
                    CheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    MeasurementsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataSources = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SampleSize = table.Column<int>(type: "int", nullable: true),
                    EvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EvaluationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ComputedResult = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Result = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaEffectivenessChecks", x => x.CheckId);
                });

            migrationBuilder.CreateTable(
                name: "CapaEffectivenessPlans",
                schema: "capa",
                columns: table => new
                {
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpectedOutcome = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CriteriaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BaselineJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ObservationStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ObservationEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReviewFrequency = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequiredEvidence = table.Column<bool>(type: "bit", nullable: false),
                    VerifierMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovalNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaEffectivenessPlans", x => x.PlanId);
                });

            migrationBuilder.CreateTable(
                name: "CapaEvidence",
                schema: "capa",
                columns: table => new
                {
                    EvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActivityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FindingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RootCauseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SourceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UploadedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaEvidence", x => x.EvidenceId);
                });

            migrationBuilder.CreateTable(
                name: "CapaFindings",
                schema: "capa",
                columns: table => new
                {
                    FindingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Confidence = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    EvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceRecordsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaFindings", x => x.FindingId);
                });

            migrationBuilder.CreateTable(
                name: "CapaImpactAssessments",
                schema: "capa",
                columns: table => new
                {
                    ImpactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    AffectedProducts = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ProductionDelays = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Rework = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Scrap = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    AdditionalInspection = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DeliveryDelays = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    MaterialWaste = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EquipmentDowntime = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CustomerDissatisfaction = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    OperationalDisruption = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    AdditionalCostAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    AdditionalCostCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    OtherImpacts = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaImpactAssessments", x => x.ImpactId);
                });

            migrationBuilder.CreateTable(
                name: "CapaInvestigationActivities",
                schema: "capa",
                columns: table => new
                {
                    ActivityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RecordsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PerformedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PerformedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaInvestigationActivities", x => x.ActivityId);
                });

            migrationBuilder.CreateTable(
                name: "CapaInvestigationParticipants",
                schema: "capa",
                columns: table => new
                {
                    ParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Responsibility = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AddedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaInvestigationParticipants", x => x.ParticipantId);
                });

            migrationBuilder.CreateTable(
                name: "CapaInvestigations",
                schema: "capa",
                columns: table => new
                {
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    MainQuestionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ScopeSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RequiredEvidence = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TargetCompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LeadInvestigatorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConclusionOutcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    ConfirmedProblem = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    ScopeConclusion = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ImpactConclusion = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    VerifiedRootCauseSummary = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    ContributingFactorsSummary = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    UnresolvedUncertainties = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SupportingEvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContradictoryEvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RecommendedActionAreas = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaInvestigations", x => x.InvestigationId);
                });

            migrationBuilder.CreateTable(
                name: "CapaProblemStatements",
                schema: "capa",
                columns: table => new
                {
                    StatementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    WhatHappened = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ExpectedOutcome = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ActualOutcome = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    DetectedWhere = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DetectionMethod = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProductProcessInvolved = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SupportingRecords = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ImmediateImpact = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaProblemStatements", x => x.StatementId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRcaAnalyses",
                schema: "capa",
                columns: table => new
                {
                    AnalysisId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    MethodVersion = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRcaAnalyses", x => x.AnalysisId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRecords",
                schema: "capa",
                columns: table => new
                {
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClassificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassificationCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PriorityReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Visibility = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DepartmentOrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponsibleManagerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetCompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ProblemStatementSubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProblemStatementApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProblemStatementApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitialRiskCategory = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CurrentRiskCategory = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    ResidualRiskCategory = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReopenedCount = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRecords", x => x.CapaId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRecurrenceMonitors",
                schema: "capa",
                columns: table => new
                {
                    MonitorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IndicatorsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ObservationPeriodDays = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    LastCheckedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastCheckSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRecurrenceMonitors", x => x.MonitorId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRelatedIncidents",
                schema: "capa",
                columns: table => new
                {
                    RelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SourceTitle = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    State = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    MatchedDimensionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRelatedIncidents", x => x.RelationId);
                });

            migrationBuilder.CreateTable(
                name: "CapaReopeningRecords",
                schema: "capa",
                columns: table => new
                {
                    ReopenId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriorClosureDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NewScope = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    UpdatedActionRequirements = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaReopeningRecords", x => x.ReopenId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRiskAssessments",
                schema: "capa",
                columns: table => new
                {
                    AssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RiskModelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModelVersion = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    InputsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AssessorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRiskAssessments", x => x.AssessmentId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRiskModels",
                schema: "capa",
                columns: table => new
                {
                    RiskModelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Method = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ConfigurationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Limitations = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRiskModels", x => x.RiskModelId);
                });

            migrationBuilder.CreateTable(
                name: "CapaRootCauses",
                schema: "capa",
                columns: table => new
                {
                    RootCauseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestigationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProcessReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MaterialReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ProductionOperation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CompetencyReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    HowItExplains = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    SupportingEvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContradictoryEvidenceIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AlternativeExplanations = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ReproductionTestingNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    NecessaryContributingFactors = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SufficientJustification = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ProposedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValidatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ValidationNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SupersededByRootCauseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaRootCauses", x => x.RootCauseId);
                });

            migrationBuilder.CreateTable(
                name: "CapaScopeAssessments",
                schema: "capa",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    ScopeType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ScopeDescription = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    KnownAffectedJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PotentiallyAffectedJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InspectedJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExcludedJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExclusionReasons = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RemainingUncertainties = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaScopeAssessments", x => x.ScopeId);
                });

            migrationBuilder.CreateTable(
                name: "CapaSettings",
                schema: "capa",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    AdvancedRcaEnabled = table.Column<bool>(type: "bit", nullable: false),
                    MandatoryRootCauseReview = table.Column<bool>(type: "bit", nullable: false),
                    RequireActionApproval = table.Column<bool>(type: "bit", nullable: false),
                    RequireEffectivenessVerification = table.Column<bool>(type: "bit", nullable: false),
                    RecurrenceMonitoringEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AnalyticsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    RequireIndependentRootCauseReview = table.Column<bool>(type: "bit", nullable: false),
                    RequireIndependentEffectivenessVerification = table.Column<bool>(type: "bit", nullable: false),
                    ContainmentReviewIntervalDays = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaSettings", x => x.OrgId);
                });

            migrationBuilder.CreateTable(
                name: "CapaSourceReferences",
                schema: "capa",
                columns: table => new
                {
                    SourceRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SourceTitle = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SourceSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Rationale = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LinkedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaSourceReferences", x => x.SourceRefId);
                });

            migrationBuilder.CreateTable(
                name: "CapaStatusHistories",
                schema: "capa",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    LinkedRecordType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    LinkedRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaStatusHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CapaActionApproval_Org_Action_Time",
                schema: "capa",
                table: "CapaActionApprovals",
                columns: new[] { "OrgId", "ActionId", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaActionDependency_Org_Depends",
                schema: "capa",
                table: "CapaActionDependencies",
                columns: new[] { "OrgId", "DependsOnActionId" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaActionDependency_Org_Action_Depends",
                schema: "capa",
                table: "CapaActionDependencies",
                columns: new[] { "OrgId", "ActionId", "DependsOnActionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaActionHistory_Org_Action_Time",
                schema: "capa",
                table: "CapaActionHistories",
                columns: new[] { "OrgId", "ActionId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaAction_Org_Capa_Type_Status",
                schema: "capa",
                table: "CapaActions",
                columns: new[] { "OrgId", "CapaId", "Type", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaAction_Org_Owner_Status_Due",
                schema: "capa",
                table: "CapaActions",
                columns: new[] { "OrgId", "OwnerMembershipId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaAction_Org_Status_Due",
                schema: "capa",
                table: "CapaActions",
                columns: new[] { "OrgId", "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaClassification_Org_Active_Sort",
                schema: "capa",
                table: "CapaClassifications",
                columns: new[] { "OrgId", "IsActive", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaClassification_Org_Code",
                schema: "capa",
                table: "CapaClassifications",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaClosureDecision_Org_Capa_Decision",
                schema: "capa",
                table: "CapaClosureDecisions",
                columns: new[] { "OrgId", "CapaId", "Decision" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaCollaborationLink_Org_Capa",
                schema: "capa",
                table: "CapaCollaborationLinks",
                columns: new[] { "OrgId", "CapaId" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaCollaborationLink_Org_Conversation",
                schema: "capa",
                table: "CapaCollaborationLinks",
                columns: new[] { "OrgId", "ConversationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaContainment_Org_Capa_Status",
                schema: "capa",
                table: "CapaContainmentActions",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaContainment_Org_QualityHold",
                schema: "capa",
                table: "CapaContainmentActions",
                columns: new[] { "OrgId", "LinkedQualityHoldId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaContainment_Org_Status_Review",
                schema: "capa",
                table: "CapaContainmentActions",
                columns: new[] { "OrgId", "Status", "NextReviewDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaContributingFactor_Org_Capa_Status",
                schema: "capa",
                table: "CapaContributingFactors",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaDeadlineExtension_Org_Action_Time",
                schema: "capa",
                table: "CapaDeadlineExtensions",
                columns: new[] { "OrgId", "ActionId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEffectivenessCheck_Org_Capa_Status",
                schema: "capa",
                table: "CapaEffectivenessChecks",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEffectivenessCheck_Org_Plan_Time",
                schema: "capa",
                table: "CapaEffectivenessChecks",
                columns: new[] { "OrgId", "PlanId", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEffectivenessPlan_Org_Capa_Status",
                schema: "capa",
                table: "CapaEffectivenessPlans",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEvidence_Org_Action",
                schema: "capa",
                table: "CapaEvidence",
                columns: new[] { "OrgId", "ActionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEvidence_Org_Capa_Time",
                schema: "capa",
                table: "CapaEvidence",
                columns: new[] { "OrgId", "CapaId", "UploadedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaFinding_Org_Capa_Status",
                schema: "capa",
                table: "CapaFindings",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaFinding_Org_Investigation",
                schema: "capa",
                table: "CapaFindings",
                columns: new[] { "OrgId", "InvestigationId" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaImpact_Org_Capa_Version",
                schema: "capa",
                table: "CapaImpactAssessments",
                columns: new[] { "OrgId", "CapaId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaActivity_Org_Investigation_Time",
                schema: "capa",
                table: "CapaInvestigationActivities",
                columns: new[] { "OrgId", "InvestigationId", "PerformedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaInvestigationParticipant_Org_Investigation_Member",
                schema: "capa",
                table: "CapaInvestigationParticipants",
                columns: new[] { "OrgId", "InvestigationId", "MembershipId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaInvestigation_Org_Capa_Status",
                schema: "capa",
                table: "CapaInvestigations",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaInvestigation_Org_Lead",
                schema: "capa",
                table: "CapaInvestigations",
                columns: new[] { "OrgId", "LeadInvestigatorMembershipId" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaProblemStatement_Org_Capa_Version",
                schema: "capa",
                table: "CapaProblemStatements",
                columns: new[] { "OrgId", "CapaId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaRcaAnalysis_Org_Investigation_Method",
                schema: "capa",
                table: "CapaRcaAnalyses",
                columns: new[] { "OrgId", "InvestigationId", "Method" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_Case",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_Classification",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "ClassificationCode" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_Created",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_Owner_Status",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "OwnerMembershipId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_Status_Updated",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "Status", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecord_Org_TargetDate",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "TargetCompletionDate" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaRecord_Org_Reference",
                schema: "capa",
                table: "CapaRecords",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecurrenceMonitor_Org_Capa_Status",
                schema: "capa",
                table: "CapaRecurrenceMonitors",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRecurrenceMonitor_Org_Status_End",
                schema: "capa",
                table: "CapaRecurrenceMonitors",
                columns: new[] { "OrgId", "Status", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRelatedIncident_Org_Capa_Source",
                schema: "capa",
                table: "CapaRelatedIncidents",
                columns: new[] { "OrgId", "CapaId", "SourceType", "SourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRelatedIncident_Org_Capa_State",
                schema: "capa",
                table: "CapaRelatedIncidents",
                columns: new[] { "OrgId", "CapaId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaReopening_Org_Capa_Time",
                schema: "capa",
                table: "CapaReopeningRecords",
                columns: new[] { "OrgId", "CapaId", "ReopenedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRiskAssessment_Org_Capa_Kind_Status",
                schema: "capa",
                table: "CapaRiskAssessments",
                columns: new[] { "OrgId", "CapaId", "Kind", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRiskModel_Org_Active",
                schema: "capa",
                table: "CapaRiskModels",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaRiskModel_Org_Code_Version",
                schema: "capa",
                table: "CapaRiskModels",
                columns: new[] { "OrgId", "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaRootCause_Org_Capa_Status",
                schema: "capa",
                table: "CapaRootCauses",
                columns: new[] { "OrgId", "CapaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaRootCause_Org_Investigation",
                schema: "capa",
                table: "CapaRootCauses",
                columns: new[] { "OrgId", "InvestigationId" });

            migrationBuilder.CreateIndex(
                name: "UX_CapaScope_Org_Capa_Version",
                schema: "capa",
                table: "CapaScopeAssessments",
                columns: new[] { "OrgId", "CapaId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaSource_Org_Capa_Type",
                schema: "capa",
                table: "CapaSourceReferences",
                columns: new[] { "OrgId", "CapaId", "SourceType" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaSource_Org_Source",
                schema: "capa",
                table: "CapaSourceReferences",
                columns: new[] { "OrgId", "SourceType", "SourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapaStatusHistory_Org_Capa_Time",
                schema: "capa",
                table: "CapaStatusHistories",
                columns: new[] { "OrgId", "CapaId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CapaActionApprovals",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaActionDependencies",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaActionHistories",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaActions",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaClassifications",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaClosureDecisions",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaCollaborationLinks",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaContainmentActions",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaContributingFactors",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaDeadlineExtensions",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaEffectivenessChecks",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaEffectivenessPlans",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaEvidence",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaFindings",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaImpactAssessments",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaInvestigationActivities",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaInvestigationParticipants",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaInvestigations",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaProblemStatements",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRcaAnalyses",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRecords",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRecurrenceMonitors",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRelatedIncidents",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaReopeningRecords",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRiskAssessments",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRiskModels",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaRootCauses",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaScopeAssessments",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaSettings",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaSourceReferences",
                schema: "capa");

            migrationBuilder.DropTable(
                name: "CapaStatusHistories",
                schema: "capa");
        }
    }
}
