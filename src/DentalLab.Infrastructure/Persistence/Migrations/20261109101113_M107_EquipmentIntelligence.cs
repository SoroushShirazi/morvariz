using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M107_EquipmentIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(16)",
                oldMaxLength: 16);

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedMembershipId",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlockedReason",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Unspecified");

            migrationBuilder.AddColumn<string>(
                name: "PolicySource",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedIncidentId",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresReturnToService",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedByMembershipId",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkPerformed",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssetTag",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "equipment",
                table: "Equipment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CalibrationApplicability",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "NotAssessed");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CommissionedAtUtc",
                schema: "equipment",
                table: "Equipment",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CommissionedByMembershipId",
                schema: "equipment",
                table: "Equipment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Criticality",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<string>(
                name: "Lifecycle",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Registered");

            migrationBuilder.AddColumn<string>(
                name: "Manufacturer",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresReturnToService",
                schema: "equipment",
                table: "Equipment",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAtUtc",
                schema: "equipment",
                table: "Equipment",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedByMembershipId",
                schema: "equipment",
                table: "Equipment",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Vendor",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "WarrantyEndDate",
                schema: "equipment",
                table: "Equipment",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EquipmentCalibrationRecords",
                schema: "equipment",
                columns: table => new
                {
                    CalibrationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PerformedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PerformedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CertificateReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CertificateAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Measurements = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AcceptanceCriteriaReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ProcedureVersion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Deviations = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    DueAt = table.Column<DateOnly>(type: "date", nullable: true),
                    ReviewStatus = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentCalibrationRecords", x => x.CalibrationId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentCapabilities",
                schema: "equipment",
                columns: table => new
                {
                    CapabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Approved = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentCapabilities", x => x.CapabilityId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentDowntimeAdjustments",
                schema: "equipment",
                columns: table => new
                {
                    AdjustmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DowntimeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousExpectedEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NewExpectedEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentDowntimeAdjustments", x => x.AdjustmentId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentDowntimeIntervals",
                schema: "equipment",
                columns: table => new
                {
                    DowntimeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpectedEndAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartSource = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EndRecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentDowntimeIntervals", x => x.DowntimeId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentIncidents",
                schema: "equipment",
                columns: table => new
                {
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SymptomCategory = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReportedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReportedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Diagnosis = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ConfirmedCause = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ConfirmedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ClosedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentIncidents", x => x.IncidentId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentLocationHistory",
                schema: "equipment",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentLocationHistory", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentMaintenanceChecklistItems",
                schema: "equipment",
                columns: table => new
                {
                    ChecklistItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Instruction = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ProcedureReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Observation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentMaintenanceChecklistItems", x => x.ChecklistItemId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentMaintenanceParts",
                schema: "equipment",
                columns: table => new
                {
                    PartUsageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StockMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Lot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentMaintenanceParts", x => x.PartUsageId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentRestrictions",
                schema: "equipment",
                columns: table => new
                {
                    RestrictionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AppliedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppliedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReleasedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReleasedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReleaseNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentRestrictions", x => x.RestrictionId);
                });

            migrationBuilder.CreateTable(
                name: "EquipmentReturnToServiceDecisions",
                schema: "equipment",
                columns: table => new
                {
                    DecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaintenanceOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Restrictions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentReturnToServiceDecisions", x => x.DecisionId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Maintenance_Org_Assignee",
                schema: "equipment",
                table: "MaintenanceOrders",
                columns: new[] { "OrgId", "AssignedMembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Org_Branch",
                schema: "equipment",
                table: "Equipment",
                columns: new[] { "OrgId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_Org_Lifecycle",
                schema: "equipment",
                table: "Equipment",
                columns: new[] { "OrgId", "Lifecycle" });

            migrationBuilder.CreateIndex(
                name: "UX_Equipment_Org_AssetTag",
                schema: "equipment",
                table: "Equipment",
                columns: new[] { "OrgId", "AssetTag" },
                unique: true,
                filter: "[AssetTag] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EquipCalibration_Org_Equipment_Performed",
                schema: "equipment",
                table: "EquipmentCalibrationRecords",
                columns: new[] { "OrgId", "EquipmentId", "PerformedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipCalibration_Org_Equipment_Review_Due",
                schema: "equipment",
                table: "EquipmentCalibrationRecords",
                columns: new[] { "OrgId", "EquipmentId", "ReviewStatus", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipCapability_Org_Effective",
                schema: "equipment",
                table: "EquipmentCapabilities",
                columns: new[] { "OrgId", "EffectiveFrom", "EffectiveTo" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipCapability_Org_Equipment_Operation",
                schema: "equipment",
                table: "EquipmentCapabilities",
                columns: new[] { "OrgId", "EquipmentId", "OperationCode" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipDowntimeAdj_Org_Downtime_At",
                schema: "equipment",
                table: "EquipmentDowntimeAdjustments",
                columns: new[] { "OrgId", "DowntimeId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipDowntime_Org_Equipment_End",
                schema: "equipment",
                table: "EquipmentDowntimeIntervals",
                columns: new[] { "OrgId", "EquipmentId", "EndedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipDowntime_Org_Equipment_Start",
                schema: "equipment",
                table: "EquipmentDowntimeIntervals",
                columns: new[] { "OrgId", "EquipmentId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipIncident_Org_Equipment_Reported",
                schema: "equipment",
                table: "EquipmentIncidents",
                columns: new[] { "OrgId", "EquipmentId", "ReportedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipIncident_Org_Status_Severity",
                schema: "equipment",
                table: "EquipmentIncidents",
                columns: new[] { "OrgId", "Status", "Severity" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipLocation_Org_Equipment_At",
                schema: "equipment",
                table: "EquipmentLocationHistory",
                columns: new[] { "OrgId", "EquipmentId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipChecklist_Org_Order_Sequence",
                schema: "equipment",
                table: "EquipmentMaintenanceChecklistItems",
                columns: new[] { "OrgId", "OrderId", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipPart_Org_Item",
                schema: "equipment",
                table: "EquipmentMaintenanceParts",
                columns: new[] { "OrgId", "ItemId" });

            migrationBuilder.CreateIndex(
                name: "UX_EquipPart_Org_Order_Movement",
                schema: "equipment",
                table: "EquipmentMaintenanceParts",
                columns: new[] { "OrgId", "OrderId", "StockMovementId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipRestriction_Org_Equipment_Active",
                schema: "equipment",
                table: "EquipmentRestrictions",
                columns: new[] { "OrgId", "EquipmentId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_EquipRts_Org_Equipment_Decided",
                schema: "equipment",
                table: "EquipmentReturnToServiceDecisions",
                columns: new[] { "OrgId", "EquipmentId", "DecidedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentCalibrationRecords",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentCapabilities",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentDowntimeAdjustments",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentDowntimeIntervals",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentIncidents",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentLocationHistory",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentMaintenanceChecklistItems",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentMaintenanceParts",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentRestrictions",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "EquipmentReturnToServiceDecisions",
                schema: "equipment");

            migrationBuilder.DropIndex(
                name: "IX_Maintenance_Org_Assignee",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_Org_Branch",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_Org_Lifecycle",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "UX_Equipment_Org_AssetTag",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "AssignedMembershipId",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "BlockedReason",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "PolicySource",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "RelatedIncidentId",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "RequiresReturnToService",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "UpdatedByMembershipId",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "WorkPerformed",
                schema: "equipment",
                table: "MaintenanceOrders");

            migrationBuilder.DropColumn(
                name: "AssetTag",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CalibrationApplicability",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CommissionedAtUtc",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CommissionedByMembershipId",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Criticality",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Lifecycle",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Manufacturer",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "RequiresReturnToService",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "UpdatedByMembershipId",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Vendor",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "WarrantyEndDate",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                schema: "equipment",
                table: "MaintenanceOrders",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32);
        }
    }
}
