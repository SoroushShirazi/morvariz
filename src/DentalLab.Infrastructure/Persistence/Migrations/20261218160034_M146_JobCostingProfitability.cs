using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M146_JobCostingProfitability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "costing");

            migrationBuilder.CreateTable(
                name: "CostAdjustments",
                schema: "costing",
                columns: table => new
                {
                    AdjustmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ConvertedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    ExchangeRate = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    ExchangeRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReportingCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CostCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CostKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    EvidenceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResultingEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResultingFinalizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostAdjustments", x => x.AdjustmentId);
                });

            migrationBuilder.CreateTable(
                name: "CostCategories",
                schema: "costing",
                columns: table => new
                {
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Classification = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CostBehavior = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DefaultAllocationMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSystemDefault = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostCategories", x => x.CategoryId);
                });

            migrationBuilder.CreateTable(
                name: "CostDataIssues",
                schema: "costing",
                columns: table => new
                {
                    IssueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceModule = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SourceRecordType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SourceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostDataIssues", x => x.IssueId);
                });

            migrationBuilder.CreateTable(
                name: "CostEntries",
                schema: "costing",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductionTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductionOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TechnicianMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CostCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CostKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceModule = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SourceRecordType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SourceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    UnitRate = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    OriginalAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    OriginalCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ExchangeRate = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    ExchangeRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExchangeRateDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ConvertedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    ReportingCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RateVersion = table.Column<int>(type: "int", nullable: true),
                    CostPolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CostPolicyVersion = table.Column<int>(type: "int", nullable: true),
                    EntryState = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IsAllocation = table.Column<bool>(type: "bit", nullable: false),
                    IsAdjustment = table.Column<bool>(type: "bit", nullable: false),
                    IsRework = table.Column<bool>(type: "bit", nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false),
                    ReversalOfEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReversedByEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedNonconformanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedCapaActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedInspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CalculationSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostEntries", x => x.EntryId);
                });

            migrationBuilder.CreateTable(
                name: "CostEntryHistories",
                schema: "costing",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostEntryHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "CostEstimateLines",
                schema: "costing",
                columns: table => new
                {
                    EstimateLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EstimateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CostCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SourceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    UnitRate = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    RateSource = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AssumptionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    MissingRate = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostEstimateLines", x => x.EstimateLineId);
                });

            migrationBuilder.CreateTable(
                name: "CostEstimates",
                schema: "costing",
                columns: table => new
                {
                    EstimateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyVersion = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    CurrentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostEstimates", x => x.EstimateId);
                });

            migrationBuilder.CreateTable(
                name: "CostEstimateVersions",
                schema: "costing",
                columns: table => new
                {
                    EstimateVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EstimateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CostingCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Completeness = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TotalDirect = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalIndirect = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalMaterial = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalConsumables = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalLabor = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalEquipment = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalExternalServices = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalRework = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalScrap = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalPackagingDelivery = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalOverhead = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    MissingInputsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalculationSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SupersededByVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostEstimateVersions", x => x.EstimateVersionId);
                });

            migrationBuilder.CreateTable(
                name: "CostingSettings",
                schema: "costing",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportingCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RevenueBasis = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TargetGrossMarginPercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    LowMarginThresholdPercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    VarianceTolerancePercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    CostingEnabled = table.Column<bool>(type: "bit", nullable: false),
                    EstimatesEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LaborCostingEnabled = table.Column<bool>(type: "bit", nullable: false),
                    EquipmentCostingEnabled = table.Column<bool>(type: "bit", nullable: false),
                    OverheadEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AnalyticsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    WipEnabled = table.Column<bool>(type: "bit", nullable: false),
                    RequireApprovedEstimateForFinalization = table.Column<bool>(type: "bit", nullable: false),
                    RequireProductionCompletionForFinalization = table.Column<bool>(type: "bit", nullable: false),
                    RequireFinalizationApproval = table.Column<bool>(type: "bit", nullable: false),
                    RequireOverheadAllocationForFinalization = table.Column<bool>(type: "bit", nullable: false),
                    RequiredCostCategoriesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MaterialCategoryRulesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostingSettings", x => x.OrgId);
                });

            migrationBuilder.CreateTable(
                name: "CostPolicies",
                schema: "costing",
                columns: table => new
                {
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CostingMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RoundingPolicy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    VarianceThresholdPercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    RequiredSourceDataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostPolicies", x => x.PolicyId);
                });

            migrationBuilder.CreateTable(
                name: "CostRates",
                schema: "costing",
                columns: table => new
                {
                    RateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RateType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ScopeType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CostCategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RateUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceDocument = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostRates", x => x.RateId);
                });

            migrationBuilder.CreateTable(
                name: "CostReconciliations",
                schema: "costing",
                columns: table => new
                {
                    ReconciliationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FinalizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OverallStatus = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    FindingsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CheckedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostReconciliations", x => x.ReconciliationId);
                });

            migrationBuilder.CreateTable(
                name: "CostReopenings",
                schema: "costing",
                columns: table => new
                {
                    ReopenId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FinalizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReopenedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostReopenings", x => x.ReopenId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentUsageEntries",
                schema: "costing",
                columns: table => new
                {
                    UsageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SetupMinutes = table.Column<int>(type: "int", nullable: false),
                    RuntimeMinutes = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AdjustmentOfUsageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdjustmentReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CostEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MissingRate = table.Column<bool>(type: "bit", nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentUsageEntries", x => x.UsageId);
                });

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                schema: "costing",
                columns: table => new
                {
                    ExchangeRateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ToCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangeRates", x => x.ExchangeRateId);
                });

            migrationBuilder.CreateTable(
                name: "JobCostFinalizations",
                schema: "costing",
                columns: table => new
                {
                    FinalizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReportingCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RevenueBasis = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TotalCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DirectCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    IndirectCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    RevenueAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    GrossProfit = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    GrossMarginPercent = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    VariableCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    ContributionMargin = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    Completeness = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    OutstandingExclusions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CostEntryIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ComponentBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SupersedesFinalizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReopenedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReopenReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobCostFinalizations", x => x.FinalizationId);
                });

            migrationBuilder.CreateTable(
                name: "LaborEntries",
                schema: "costing",
                columns: table => new
                {
                    LaborEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TechnicianMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    BreakMinutes = table.Column<int>(type: "int", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    LaborCategory = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsRework = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AdjustmentOfLaborEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdjustmentReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CostEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MissingRate = table.Column<bool>(type: "bit", nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LaborEntries", x => x.LaborEntryId);
                });

            migrationBuilder.CreateTable(
                name: "OverheadAllocations",
                schema: "costing",
                columns: table => new
                {
                    AllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyVersion = table.Column<int>(type: "int", nullable: false),
                    RunKey = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AllocationMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceExpenseAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    BasisTotal = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    BasisValue = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    TotalPool = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CostEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CalculationSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OverheadAllocations", x => x.AllocationId);
                });

            migrationBuilder.CreateTable(
                name: "OverheadPolicies",
                schema: "costing",
                columns: table => new
                {
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AllocationMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    FormulaJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    SourceDocument = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OverheadPolicies", x => x.PolicyId);
                });

            migrationBuilder.CreateTable(
                name: "SharedEquipmentBatchAllocations",
                schema: "costing",
                columns: table => new
                {
                    AllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    RuntimeMinutes = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: true),
                    ShareFactor = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    AllocatedCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    CostEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharedEquipmentBatchAllocations", x => x.AllocationId);
                });

            migrationBuilder.CreateTable(
                name: "SharedEquipmentBatches",
                schema: "costing",
                columns: table => new
                {
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SetupMinutes = table.Column<int>(type: "int", nullable: false),
                    RuntimeMinutes = table.Column<int>(type: "int", nullable: false),
                    TotalQuantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    AllocationMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MissingRate = table.Column<bool>(type: "bit", nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResultSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharedEquipmentBatches", x => x.BatchId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CostAdjustment_Org_Case_Status",
                schema: "costing",
                table: "CostAdjustments",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_CostAdjustment_Org_IdempotencyKey",
                schema: "costing",
                table: "CostAdjustments",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostCategory_Org_Active_Sort",
                schema: "costing",
                table: "CostCategories",
                columns: new[] { "OrgId", "IsActive", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_CostCategory_Org_Code",
                schema: "costing",
                table: "CostCategories",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostDataIssue_Org_Case_Status",
                schema: "costing",
                table: "CostDataIssues",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CostDataIssue_Org_Source",
                schema: "costing",
                table: "CostDataIssues",
                columns: new[] { "OrgId", "SourceModule", "SourceRecordType", "SourceRecordId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CostDataIssue_Org_Status_Category",
                schema: "costing",
                table: "CostDataIssues",
                columns: new[] { "OrgId", "Status", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEntry_Org_Case_Category",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "CaseId", "CategoryCode" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEntry_Org_Case_State",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "CaseId", "EntryState" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEntry_Org_EffectiveDate",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "EffectiveDate" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEntry_Org_Source",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "SourceModule", "SourceRecordType", "SourceRecordId" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEntry_Org_State_Recorded",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "EntryState", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CostEntry_Org_IdempotencyKey",
                schema: "costing",
                table: "CostEntries",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostEntryHistory_Org_Entry_Time",
                schema: "costing",
                table: "CostEntryHistories",
                columns: new[] { "OrgId", "EntryId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEstimateLine_Org_Version_Sort",
                schema: "costing",
                table: "CostEstimateLines",
                columns: new[] { "OrgId", "EstimateVersionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_CostEstimate_Org_Case_Updated",
                schema: "costing",
                table: "CostEstimates",
                columns: new[] { "OrgId", "CaseId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CostEstimate_Org_OpKey",
                schema: "costing",
                table: "CostEstimates",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_CostEstimateVersion_Org_Estimate_Version",
                schema: "costing",
                table: "CostEstimateVersions",
                columns: new[] { "OrgId", "EstimateId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostPolicy_Org_Status_Effective",
                schema: "costing",
                table: "CostPolicies",
                columns: new[] { "OrgId", "Status", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "UX_CostPolicy_Org_Code_Version",
                schema: "costing",
                table: "CostPolicies",
                columns: new[] { "OrgId", "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostRate_Org_Status_Type_Scope_Resource_Date",
                schema: "costing",
                table: "CostRates",
                columns: new[] { "OrgId", "Status", "RateType", "ScopeType", "ResourceId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "UX_CostRate_Org_Type_Scope_Resource_Version",
                schema: "costing",
                table: "CostRates",
                columns: new[] { "OrgId", "RateType", "ScopeType", "ResourceId", "Version" },
                unique: true,
                filter: "[ResourceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CostReconciliation_Org_Case_Time",
                schema: "costing",
                table: "CostReconciliations",
                columns: new[] { "OrgId", "CaseId", "CheckedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CostReopening_Org_Case_Time",
                schema: "costing",
                table: "CostReopenings",
                columns: new[] { "OrgId", "CaseId", "ReopenedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsage_Org_Case_Status",
                schema: "costing",
                table: "EquipmentUsageEntries",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentUsage_Org_Equipment_Time",
                schema: "costing",
                table: "EquipmentUsageEntries",
                columns: new[] { "OrgId", "EquipmentId", "StartedAtUtc", "EndedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentUsage_Org_OpKey",
                schema: "costing",
                table: "EquipmentUsageEntries",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRate_Org_Pair_Status_Date",
                schema: "costing",
                table: "ExchangeRates",
                columns: new[] { "OrgId", "FromCurrency", "ToCurrency", "Status", "EffectiveDate" });

            migrationBuilder.CreateIndex(
                name: "UX_ExchangeRate_Org_Pair_Date_Version",
                schema: "costing",
                table: "ExchangeRates",
                columns: new[] { "OrgId", "FromCurrency", "ToCurrency", "EffectiveDate", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobCostFinalization_Org_Case_Status",
                schema: "costing",
                table: "JobCostFinalizations",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_JobCostFinalization_Org_Case_Version",
                schema: "costing",
                table: "JobCostFinalizations",
                columns: new[] { "OrgId", "CaseId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LaborEntry_Org_Case_Status",
                schema: "costing",
                table: "LaborEntries",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LaborEntry_Org_Tech_Time",
                schema: "costing",
                table: "LaborEntries",
                columns: new[] { "OrgId", "TechnicianMembershipId", "StartAtUtc", "EndAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_LaborEntry_Org_OpKey",
                schema: "costing",
                table: "LaborEntries",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OverheadAllocation_Org_Case_Status",
                schema: "costing",
                table: "OverheadAllocations",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OverheadAllocation_Org_Category_Period",
                schema: "costing",
                table: "OverheadAllocations",
                columns: new[] { "OrgId", "CategoryCode", "PeriodStart", "PeriodEnd" });

            migrationBuilder.CreateIndex(
                name: "UX_OverheadAllocation_Org_Run_Case",
                schema: "costing",
                table: "OverheadAllocations",
                columns: new[] { "OrgId", "RunKey", "CaseId" },
                unique: true,
                filter: "[CaseId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OverheadPolicy_Org_Status_Code",
                schema: "costing",
                table: "OverheadPolicies",
                columns: new[] { "OrgId", "Status", "Code" });

            migrationBuilder.CreateIndex(
                name: "UX_OverheadPolicy_Org_Code_Version",
                schema: "costing",
                table: "OverheadPolicies",
                columns: new[] { "OrgId", "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SharedBatchAllocation_Org_Batch",
                schema: "costing",
                table: "SharedEquipmentBatchAllocations",
                columns: new[] { "OrgId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_SharedBatchAllocation_Org_Case",
                schema: "costing",
                table: "SharedEquipmentBatchAllocations",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_SharedEquipmentBatch_Org_Equipment_Date",
                schema: "costing",
                table: "SharedEquipmentBatches",
                columns: new[] { "OrgId", "EquipmentId", "WorkDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SharedEquipmentBatch_Org_Status",
                schema: "costing",
                table: "SharedEquipmentBatches",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_SharedEquipmentBatch_Org_OpKey",
                schema: "costing",
                table: "SharedEquipmentBatches",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CostAdjustments",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostCategories",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostDataIssues",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostEntries",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostEntryHistories",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostEstimateLines",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostEstimates",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostEstimateVersions",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostingSettings",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostPolicies",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostRates",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostReconciliations",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "CostReopenings",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "EquipmentUsageEntries",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "ExchangeRates",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "JobCostFinalizations",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "LaborEntries",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "OverheadAllocations",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "OverheadPolicies",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "SharedEquipmentBatchAllocations",
                schema: "costing");

            migrationBuilder.DropTable(
                name: "SharedEquipmentBatches",
                schema: "costing");
        }
    }
}
