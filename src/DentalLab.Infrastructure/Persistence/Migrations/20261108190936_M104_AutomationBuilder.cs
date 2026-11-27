using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M104_AutomationBuilder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "automation");

            migrationBuilder.CreateTable(
                name: "AutomationApprovals",
                schema: "automation",
                columns: table => new
                {
                    ApprovalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutomationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationApprovals", x => x.ApprovalId);
                });

            migrationBuilder.CreateTable(
                name: "AutomationDefinitions",
                schema: "automation",
                columns: table => new
                {
                    AutomationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Activation = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationDefinitions", x => x.AutomationId);
                });

            migrationBuilder.CreateTable(
                name: "AutomationExecutions",
                schema: "automation",
                columns: table => new
                {
                    ExecutionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutomationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TriggerKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TriggerKind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    InitiatingMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ErrorCategory = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ChainDepth = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationExecutions", x => x.ExecutionId);
                });

            migrationBuilder.CreateTable(
                name: "AutomationNodeExecutions",
                schema: "automation",
                columns: table => new
                {
                    NodeExecutionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExecutionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NodeId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    NodeType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    NodeKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Attempt = table.Column<int>(type: "int", nullable: false),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OutputJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorCategory = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationNodeExecutions", x => x.NodeExecutionId);
                });

            migrationBuilder.CreateTable(
                name: "AutomationSchedules",
                schema: "automation",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutomationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Recurrence = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TimeOfDay = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Weekday = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    NextRunUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastRunUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationSchedules", x => x.ScheduleId);
                });

            migrationBuilder.CreateTable(
                name: "AutomationVersions",
                schema: "automation",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutomationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    TriggerKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    GraphJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ValidationJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SimulationJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChangeSummary = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_AutomationVersions", x => x.VersionId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationApproval_Org_Automation",
                schema: "automation",
                table: "AutomationApprovals",
                columns: new[] { "OrgId", "AutomationId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationDefinition_Org_Activation",
                schema: "automation",
                table: "AutomationDefinitions",
                columns: new[] { "OrgId", "Activation" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationDefinition_Org_Updated",
                schema: "automation",
                table: "AutomationDefinitions",
                columns: new[] { "OrgId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationExecution_Org_Automation_Started",
                schema: "automation",
                table: "AutomationExecutions",
                columns: new[] { "OrgId", "AutomationId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationExecution_Org_Status",
                schema: "automation",
                table: "AutomationExecutions",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_AutomationExecution_Org_Key",
                schema: "automation",
                table: "AutomationExecutions",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AutomationNodeExecution_Org_Execution",
                schema: "automation",
                table: "AutomationNodeExecutions",
                columns: new[] { "OrgId", "ExecutionId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationSchedule_Due",
                schema: "automation",
                table: "AutomationSchedules",
                columns: new[] { "Enabled", "NextRunUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationSchedule_Org_Automation",
                schema: "automation",
                table: "AutomationSchedules",
                columns: new[] { "OrgId", "AutomationId" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationVersion_Org_Status",
                schema: "automation",
                table: "AutomationVersions",
                columns: new[] { "OrgId", "AutomationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_AutomationVersion_Org_Automation_Number",
                schema: "automation",
                table: "AutomationVersions",
                columns: new[] { "OrgId", "AutomationId", "VersionNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutomationApprovals",
                schema: "automation");

            migrationBuilder.DropTable(
                name: "AutomationDefinitions",
                schema: "automation");

            migrationBuilder.DropTable(
                name: "AutomationExecutions",
                schema: "automation");

            migrationBuilder.DropTable(
                name: "AutomationNodeExecutions",
                schema: "automation");

            migrationBuilder.DropTable(
                name: "AutomationSchedules",
                schema: "automation");

            migrationBuilder.DropTable(
                name: "AutomationVersions",
                schema: "automation");
        }
    }
}
