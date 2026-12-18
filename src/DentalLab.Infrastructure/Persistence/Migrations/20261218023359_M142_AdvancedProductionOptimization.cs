using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M142_AdvancedProductionOptimization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CalendarExceptions",
                schema: "scheduling",
                columns: table => new
                {
                    ExceptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    StartMinute = table.Column<int>(type: "int", nullable: true),
                    EndMinute = table.Column<int>(type: "int", nullable: true),
                    BreakStartMinute = table.Column<int>(type: "int", nullable: true),
                    BreakEndMinute = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarExceptions", x => x.ExceptionId);
                });

            migrationBuilder.CreateTable(
                name: "CalendarShifts",
                schema: "scheduling",
                columns: table => new
                {
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartMinute = table.Column<int>(type: "int", nullable: false),
                    EndMinute = table.Column<int>(type: "int", nullable: false),
                    BreakStartMinute = table.Column<int>(type: "int", nullable: true),
                    BreakEndMinute = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarShifts", x => x.ShiftId);
                });

            migrationBuilder.CreateTable(
                name: "CaseRoutingSnapshots",
                schema: "scheduling",
                columns: table => new
                {
                    SnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoutingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoutingVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoutingCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RoutingName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProductCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AppliedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppliedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseRoutingSnapshots", x => x.SnapshotId);
                });

            migrationBuilder.CreateTable(
                name: "OptimizationRuns",
                schema: "scheduling",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AlgorithmName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    AlgorithmVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PriorityPolicy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DefaultDurationMinutes = table.Column<int>(type: "int", nullable: false),
                    HorizonStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    HorizonEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    HorizonDays = table.Column<int>(type: "int", nullable: false),
                    InputHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConstraintsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    WeightsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CancelRequested = table.Column<bool>(type: "bit", nullable: false),
                    ProposalPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProposalVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersededByRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptimizationRuns", x => x.RunId);
                });

            migrationBuilder.CreateTable(
                name: "OptimizationSimulations",
                schema: "scheduling",
                columns: table => new
                {
                    SimulationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ScenarioType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BaseRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    InputHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ScenarioJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptimizationSimulations", x => x.SimulationId);
                });

            migrationBuilder.CreateTable(
                name: "ProductionCalendars",
                schema: "scheduling",
                columns: table => new
                {
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScopeKind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionCalendars", x => x.CalendarId);
                });

            migrationBuilder.CreateTable(
                name: "ProductionRoutings",
                schema: "scheduling",
                columns: table => new
                {
                    RoutingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProductCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CurrentPublishedVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionRoutings", x => x.RoutingId);
                });

            migrationBuilder.CreateTable(
                name: "ProductionRoutingVersions",
                schema: "scheduling",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoutingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    OperationsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SnapshotHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VersionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionRoutingVersions", x => x.VersionId);
                });

            migrationBuilder.CreateTable(
                name: "ProductionScheduleActivations",
                schema: "scheduling",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActiveRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActivePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActiveVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionScheduleActivations", x => new { x.OrgId, x.BranchKey });
                });

            migrationBuilder.CreateTable(
                name: "ResourceUnavailability",
                schema: "scheduling",
                columns: table => new
                {
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceKind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceUnavailability", x => x.BlockId);
                });

            migrationBuilder.CreateTable(
                name: "TaskPlanningDetails",
                schema: "scheduling",
                columns: table => new
                {
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoutingVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperationKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    OperationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RequiredWorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequiredWorkcellCategory = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    RequiredEquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequiredSkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlannedMinutes = table.Column<int>(type: "int", nullable: true),
                    SetupMinutes = table.Column<int>(type: "int", nullable: false),
                    CleanupMinutes = table.Column<int>(type: "int", nullable: false),
                    CanInterrupt = table.Column<bool>(type: "bit", nullable: false),
                    RequiresTechnician = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskPlanningDetails", x => x.TaskId);
                });

            migrationBuilder.CreateTable(
                name: "WorkcellProfiles",
                schema: "scheduling",
                columns: table => new
                {
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    CapacityUnit = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkcellProfiles", x => x.WorkcellId);
                });

            migrationBuilder.CreateIndex(
                name: "UX_CalendarException_Org_Calendar_Date",
                schema: "scheduling",
                table: "CalendarExceptions",
                columns: new[] { "OrgId", "CalendarId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CalendarShift_Org_Calendar_Day",
                schema: "scheduling",
                table: "CalendarShifts",
                columns: new[] { "OrgId", "CalendarId", "DayOfWeek" });

            migrationBuilder.CreateIndex(
                name: "UX_CaseRoutingSnapshot_Org_Case",
                schema: "scheduling",
                table: "CaseRoutingSnapshots",
                columns: new[] { "OrgId", "CaseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationRun_Org_Created",
                schema: "scheduling",
                table: "OptimizationRuns",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationRun_Org_Status",
                schema: "scheduling",
                table: "OptimizationRuns",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_OptimizationRun_Org_Idempotency",
                schema: "scheduling",
                table: "OptimizationRuns",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OptimizationSimulation_Org_Created",
                schema: "scheduling",
                table: "OptimizationSimulations",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionCalendar_Org_Active",
                schema: "scheduling",
                table: "ProductionCalendars",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionCalendar_Org_Scope",
                schema: "scheduling",
                table: "ProductionCalendars",
                columns: new[] { "OrgId", "ScopeKind", "ScopeId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionRouting_Org_Status_Updated",
                schema: "scheduling",
                table: "ProductionRoutings",
                columns: new[] { "OrgId", "Status", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_ProductionRouting_Org_Code",
                schema: "scheduling",
                table: "ProductionRoutings",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionRoutingVersion_Org_Routing_Status",
                schema: "scheduling",
                table: "ProductionRoutingVersions",
                columns: new[] { "OrgId", "RoutingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ProductionRoutingVersion_Org_Routing_Number",
                schema: "scheduling",
                table: "ProductionRoutingVersions",
                columns: new[] { "OrgId", "RoutingId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceUnavailability_Org_Resource_Start",
                schema: "scheduling",
                table: "ResourceUnavailability",
                columns: new[] { "OrgId", "ResourceKind", "ResourceId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskPlanningDetail_Org_Case",
                schema: "scheduling",
                table: "TaskPlanningDetails",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskPlanningDetail_Org_RoutingVersion",
                schema: "scheduling",
                table: "TaskPlanningDetails",
                columns: new[] { "OrgId", "RoutingVersionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalendarExceptions",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "CalendarShifts",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "CaseRoutingSnapshots",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "OptimizationRuns",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "OptimizationSimulations",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ProductionCalendars",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ProductionRoutings",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ProductionRoutingVersions",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ProductionScheduleActivations",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ResourceUnavailability",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "TaskPlanningDetails",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "WorkcellProfiles",
                schema: "scheduling");
        }
    }
}
