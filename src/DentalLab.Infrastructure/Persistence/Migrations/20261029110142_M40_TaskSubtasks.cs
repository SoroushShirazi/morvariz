using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M40_TaskSubtasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentTaskId",
                schema: "cases",
                table: "ProductionTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTask_Org_Parent",
                schema: "cases",
                table: "ProductionTasks",
                columns: new[] { "OrgId", "ParentTaskId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductionTask_Org_Parent",
                schema: "cases",
                table: "ProductionTasks");

            migrationBuilder.DropColumn(
                name: "ParentTaskId",
                schema: "cases",
                table: "ProductionTasks");
        }
    }
}
