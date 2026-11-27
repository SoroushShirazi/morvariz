// M130: Phase 14 — actor-scoped audit history index. Additive only:
// - IX_Audit_Actor_Time on (ActorId, OccurredAtUtc) serves /me/activity,
//   which filters ActorId-only across tenants (cross-tenant by design: rows
//   returned are strictly the caller's own actions) with recency ordering.
//   Before: full scan (629 logical reads on the current Test_E2E volume).
// No data moves; existing indexes and rows are untouched.

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M130_AuditActorIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Audit_Actor_Time",
                schema: "audit",
                table: "AuditEvents",
                columns: new[] { "ActorId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Audit_Actor_Time",
                schema: "audit",
                table: "AuditEvents");
        }
    }
}
