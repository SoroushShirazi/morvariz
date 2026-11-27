using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M124_WorkflowEngineAndOrgStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema("org");
            migrationBuilder.EnsureSchema("workflow");

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveRoleId",
                schema: "identity",
                table: "MemberHomeLayouts",
                type: "uniqueidentifier",
                nullable: true);

            // ----------------------------------------------------------------
            // Organizational structure (schema `org`) — descriptive, distinct
            // from RBAC. Permissions remain role-only.
            // ----------------------------------------------------------------

            migrationBuilder.CreateTable(
                name: "OrgUnits",
                schema: "org",
                columns: table => new
                {
                    OrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ManagerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrgUnits", x => x.OrgUnitId);
                });

            migrationBuilder.CreateTable(
                name: "JobPositions",
                schema: "org",
                columns: table => new
                {
                    JobPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobPositions", x => x.JobPositionId);
                });

            migrationBuilder.CreateTable(
                name: "OrgUnitMembers",
                schema: "org",
                columns: table => new
                {
                    OrgUnitMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsLead = table.Column<bool>(type: "bit", nullable: false),
                    JoinedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrgUnitMembers", x => x.OrgUnitMemberId);
                });

            migrationBuilder.CreateTable(
                name: "MembershipPositions",
                schema: "org",
                columns: table => new
                {
                    MembershipPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipPositions", x => x.MembershipPositionId);
                });

            // ----------------------------------------------------------------
            // Configurable workflow engine (schema `workflow`).
            // ----------------------------------------------------------------

            migrationBuilder.CreateTable(
                name: "WorkflowDefinitions",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PublishedVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowDefinitions", x => x.WorkflowDefinitionId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowVersions",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ChangeSummary = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowVersions", x => x.WorkflowVersionId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowInstances",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    StartedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PausedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowInstances", x => x.WorkflowInstanceId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowStages",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    StageType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    PositionX = table.Column<double>(type: "float", nullable: false),
                    PositionY = table.Column<double>(type: "float", nullable: false),
                    AssignmentMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AssigneeMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssigneeRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssigneeOrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueHours = table.Column<int>(type: "int", nullable: true),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AllowReturn = table.Column<bool>(type: "bit", nullable: false),
                    FormSchemaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChecklistJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowStages", x => x.WorkflowStageId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowTransitions",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowTransitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ConditionJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowTransitions", x => x.WorkflowTransitionId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowStageInstances",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowStageInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Attempt = table.Column<int>(type: "int", nullable: false),
                    ForkStageInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    ActivatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowStageInstances", x => x.WorkflowStageInstanceId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowTasks",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowStageInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AssignmentMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AssignedMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedOrgUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BlockReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FormDataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChecklistStateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowTasks", x => x.WorkflowTaskId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowTaskAssignments",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowTaskAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowTaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AssignedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UnassignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowTaskAssignments", x => x.WorkflowTaskAssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowTransitionHistories",
                schema: "workflow",
                columns: table => new
                {
                    WorkflowTransitionHistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowTransitionHistories", x => x.WorkflowTransitionHistoryId);
                });

            // ----------------------------------------------------------------
            // Indexes.
            // ----------------------------------------------------------------

            migrationBuilder.CreateIndex(
                name: "IX_MemberHomeLayouts_OrgId",
                schema: "identity",
                table: "MemberHomeLayouts",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnit_Org_Kind_Active",
                schema: "org",
                table: "OrgUnits",
                columns: new[] { "OrgId", "Kind", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnit_Org_Parent_Order",
                schema: "org",
                table: "OrgUnits",
                columns: new[] { "OrgId", "ParentId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "UX_OrgUnitMember_Org_Unit_Member",
                schema: "org",
                table: "OrgUnitMembers",
                columns: new[] { "OrgId", "OrgUnitId", "MembershipId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrgUnitMember_Org_Member",
                schema: "org",
                table: "OrgUnitMembers",
                columns: new[] { "OrgId", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobPosition_Org_Active",
                schema: "org",
                table: "JobPositions",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPosition_Org_Member_Active",
                schema: "org",
                table: "MembershipPositions",
                columns: new[] { "OrgId", "MembershipId", "EffectiveToUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPosition_Org_Position",
                schema: "org",
                table: "MembershipPositions",
                columns: new[] { "OrgId", "JobPositionId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkflowDefinition_Org_Name",
                schema: "workflow",
                table: "WorkflowDefinitions",
                columns: new[] { "OrgId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinition_Org_Active_Updated",
                schema: "workflow",
                table: "WorkflowDefinitions",
                columns: new[] { "OrgId", "IsActive", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkflowVersion_Org_Definition_Number",
                schema: "workflow",
                table: "WorkflowVersions",
                columns: new[] { "OrgId", "WorkflowDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowVersion_Org_Definition_Status",
                schema: "workflow",
                table: "WorkflowVersions",
                columns: new[] { "OrgId", "WorkflowDefinitionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstance_Org_Case_Status",
                schema: "workflow",
                table: "WorkflowInstances",
                columns: new[] { "OrgId", "CaseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstance_Org_Status_Started",
                schema: "workflow",
                table: "WorkflowInstances",
                columns: new[] { "OrgId", "Status", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstance_Org_Version",
                schema: "workflow",
                table: "WorkflowInstances",
                columns: new[] { "OrgId", "WorkflowVersionId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkflowStage_Org_Version_Key",
                schema: "workflow",
                table: "WorkflowStages",
                columns: new[] { "OrgId", "WorkflowVersionId", "StageKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStage_Org_Version_Order",
                schema: "workflow",
                table: "WorkflowStages",
                columns: new[] { "OrgId", "WorkflowVersionId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTransition_Org_Version_From",
                schema: "workflow",
                table: "WorkflowTransitions",
                columns: new[] { "OrgId", "WorkflowVersionId", "FromStageId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTransition_Org_Version_To",
                schema: "workflow",
                table: "WorkflowTransitions",
                columns: new[] { "OrgId", "WorkflowVersionId", "ToStageId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStageInstance_Org_Instance_Status",
                schema: "workflow",
                table: "WorkflowStageInstances",
                columns: new[] { "OrgId", "WorkflowInstanceId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStageInstance_Org_Fork",
                schema: "workflow",
                table: "WorkflowStageInstances",
                columns: new[] { "OrgId", "ForkStageInstanceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTask_Org_Assignee_Status_Due",
                schema: "workflow",
                table: "WorkflowTasks",
                columns: new[] { "OrgId", "AssignedMembershipId", "Status", "DueAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTask_Org_Unit_Status",
                schema: "workflow",
                table: "WorkflowTasks",
                columns: new[] { "OrgId", "AssignedOrgUnitId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTask_Org_Instance",
                schema: "workflow",
                table: "WorkflowTasks",
                columns: new[] { "OrgId", "WorkflowInstanceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTask_Org_Status_Due",
                schema: "workflow",
                table: "WorkflowTasks",
                columns: new[] { "OrgId", "Status", "DueAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskAssignment_Org_Task_At",
                schema: "workflow",
                table: "WorkflowTaskAssignments",
                columns: new[] { "OrgId", "WorkflowTaskId", "AssignedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTaskAssignment_Org_Member_Active",
                schema: "workflow",
                table: "WorkflowTaskAssignments",
                columns: new[] { "OrgId", "MembershipId", "UnassignedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowTransitionHistory_Org_Instance_At",
                schema: "workflow",
                table: "WorkflowTransitionHistories",
                columns: new[] { "OrgId", "WorkflowInstanceId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkflowTransitionHistories",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowTaskAssignments",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowTasks",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowStageInstances",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowTransitions",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowStages",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowInstances",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowVersions",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "WorkflowDefinitions",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "MembershipPositions",
                schema: "org");

            migrationBuilder.DropTable(
                name: "OrgUnitMembers",
                schema: "org");

            migrationBuilder.DropTable(
                name: "JobPositions",
                schema: "org");

            migrationBuilder.DropTable(
                name: "OrgUnits",
                schema: "org");

            migrationBuilder.DropColumn(
                name: "ActiveRoleId",
                schema: "identity",
                table: "MemberHomeLayouts");
        }
    }
}
