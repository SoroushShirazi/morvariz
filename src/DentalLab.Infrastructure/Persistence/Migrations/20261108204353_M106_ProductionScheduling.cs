using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M106_ProductionScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "scheduling");

            migrationBuilder.CreateTable(
                name: "ScheduleAllocations",
                schema: "scheduling",
                columns: table => new
                {
                    AllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkcellName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    SequencedAfterTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DurationSource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Locked = table.Column<bool>(type: "bit", nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false),
                    ManualReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleAllocations", x => x.AllocationId);
                });

            migrationBuilder.CreateTable(
                name: "SchedulePlans",
                schema: "scheduling",
                columns: table => new
                {
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CurrentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchedulePlans", x => x.PlanId);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleVersions",
                schema: "scheduling",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AssumptionMinutes = table.Column<int>(type: "int", nullable: false),
                    WindowStartMinute = table.Column<int>(type: "int", nullable: false),
                    WindowEndMinute = table.Column<int>(type: "int", nullable: false),
                    Workdays = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    HorizonDays = table.Column<int>(type: "int", nullable: false),
                    SolverStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AlgorithmVersion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ScheduledCount = table.Column<int>(type: "int", nullable: false),
                    UnscheduledCount = table.Column<int>(type: "int", nullable: false),
                    TardinessMinutes = table.Column<int>(type: "int", nullable: false),
                    MakespanMinutes = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleVersions", x => x.VersionId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAllocation_Org_Cell_Interval",
                schema: "scheduling",
                table: "ScheduleAllocations",
                columns: new[] { "OrgId", "WorkcellId", "StartUtc", "EndUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAllocation_Org_Version_Start",
                schema: "scheduling",
                table: "ScheduleAllocations",
                columns: new[] { "OrgId", "VersionId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SchedulePlan_Org_Status",
                schema: "scheduling",
                table: "SchedulePlans",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SchedulePlan_Org_Updated",
                schema: "scheduling",
                table: "SchedulePlans",
                columns: new[] { "OrgId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_ScheduleVersion_Org_Plan_Number",
                schema: "scheduling",
                table: "ScheduleVersions",
                columns: new[] { "OrgId", "PlanId", "VersionNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScheduleAllocations",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "SchedulePlans",
                schema: "scheduling");

            migrationBuilder.DropTable(
                name: "ScheduleVersions",
                schema: "scheduling");
        }
    }
}
