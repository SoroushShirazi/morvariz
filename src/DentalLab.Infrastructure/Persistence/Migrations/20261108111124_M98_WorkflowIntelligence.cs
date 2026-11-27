using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M98_WorkflowIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkflowInsightReviews",
                schema: "cases",
                columns: table => new
                {
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsightKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    WorkflowKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowInsightReviews", x => x.ReviewId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QualityInspection_Org_Time",
                schema: "cases",
                table: "QualityInspections",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTask_Org_Completed",
                schema: "cases",
                table: "ProductionTasks",
                columns: new[] { "OrgId", "CompletedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTask_Org_Status_Created",
                schema: "cases",
                table: "ProductionTasks",
                columns: new[] { "OrgId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionOperation_Org_Status_Completed",
                schema: "cases",
                table: "ProductionOperations",
                columns: new[] { "OrgId", "Status", "CompletedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DesignHandoff_Org_Status_Created",
                schema: "cases",
                table: "DesignHandoffs",
                columns: new[] { "OrgId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CaseEvent_Org_Action_Time",
                schema: "cases",
                table: "CaseEvents",
                columns: new[] { "OrgId", "Action", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInsightReview_Org_Key_Time",
                schema: "cases",
                table: "WorkflowInsightReviews",
                columns: new[] { "OrgId", "InsightKey", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInsightReview_Org_Workflow_Time",
                schema: "cases",
                table: "WorkflowInsightReviews",
                columns: new[] { "OrgId", "WorkflowKey", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkflowInsightReviews",
                schema: "cases");

            migrationBuilder.DropIndex(
                name: "IX_QualityInspection_Org_Time",
                schema: "cases",
                table: "QualityInspections");

            migrationBuilder.DropIndex(
                name: "IX_ProductionTask_Org_Completed",
                schema: "cases",
                table: "ProductionTasks");

            migrationBuilder.DropIndex(
                name: "IX_ProductionTask_Org_Status_Created",
                schema: "cases",
                table: "ProductionTasks");

            migrationBuilder.DropIndex(
                name: "IX_ProductionOperation_Org_Status_Completed",
                schema: "cases",
                table: "ProductionOperations");

            migrationBuilder.DropIndex(
                name: "IX_DesignHandoff_Org_Status_Created",
                schema: "cases",
                table: "DesignHandoffs");

            migrationBuilder.DropIndex(
                name: "IX_CaseEvent_Org_Action_Time",
                schema: "cases",
                table: "CaseEvents");
        }
    }
}
