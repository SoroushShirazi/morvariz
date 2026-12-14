// M133: scheduled-report single-flight + cycle idempotency. Additive only:
// - UX_ReportSchedule_Report_Owner unique on (ReportId, OwnerMembershipId):
//   one subscription per (report, owner). A concurrent double-POST surfaces
//   as a catchable unique conflict; the loser re-reads and updates the winner.
// - ReportRuns.ScheduledDueAtUtc (nullable): the schedule cycle a run
//   belongs to. Equality per (report, owner, due instant) makes at-least-once
//   redelivery idempotent and lets a stale Running run be swept.

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M133_ReportScheduleSingleFlight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledDueAtUtc",
                schema: "analytics",
                table: "ReportRuns",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_ReportSchedule_Report_Owner",
                schema: "analytics",
                table: "ReportSchedules",
                columns: new[] { "ReportId", "OwnerMembershipId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ReportSchedule_Report_Owner",
                schema: "analytics",
                table: "ReportSchedules");

            migrationBuilder.DropColumn(
                name: "ScheduledDueAtUtc",
                schema: "analytics",
                table: "ReportRuns");
        }
    }
}
