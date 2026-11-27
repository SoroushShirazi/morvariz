using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M118_CustomerSegmentAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerSegmentAssignments",
                schema: "analytics",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Segment = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RulesVersion = table.Column<int>(type: "int", nullable: false),
                    ReasonFlags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EvaluationDateUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EvaluatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerSegmentAssignments", x => x.AssignmentId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSegment_Org_Clinic_Date",
                schema: "analytics",
                table: "CustomerSegmentAssignments",
                columns: new[] { "OrgId", "ClinicId", "EvaluationDateUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSegment_Org_Segment",
                schema: "analytics",
                table: "CustomerSegmentAssignments",
                columns: new[] { "OrgId", "Segment" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerSegmentAssignments",
                schema: "analytics");
        }
    }
}
