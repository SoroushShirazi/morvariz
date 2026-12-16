using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// H1/H3 data backfill (no schema change). Two governance permissions joined
    /// the catalog after organizations already existed:
    /// <list type="bullet">
    /// <item><c>retention.manage</c> — retention policy, privacy intake and
    /// internal reviews move off the unrelated <c>users.manage</c> grant;</item>
    /// <item><c>reports.manage</c> — report create/delete/execute/share move
    /// off the read-only <c>reports.view</c> grant.</item>
    /// </list>
    /// Without this backfill, flipping the endpoint/service gates would 403
    /// every existing administrator. The migration is additive and idempotent:
    /// only canonical <c>Administrator</c> roles are topped up, only the two
    /// new permissions are inserted, nothing is removed, and the
    /// <c>NOT EXISTS</c> guards make a manual re-run harmless. Custom roles that
    /// merely held <c>users.manage</c> are deliberately not widened — that grant
    /// was never the retention authority.
    /// </summary>
    [DbContext(typeof(OperationsDbContext))]
    [Migration("20261214120000_M138_RetentionAndReportsManageBackfill")]
    public partial class M138_RetentionAndReportsManageBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO [identity].[RolePermissions] ([RoleId], [Permission])
                SELECT r.[RoleId], g.[Permission]
                FROM [identity].[OrgRoles] r
                CROSS JOIN (VALUES (N'retention.manage'), (N'reports.view'), (N'reports.manage')) AS g([Permission])
                WHERE r.[Name] = N'Administrator'
                  AND NOT EXISTS (
                      SELECT 1
                      FROM [identity].[RolePermissions] p
                      WHERE p.[RoleId] = r.[RoleId]
                        AND p.[Permission] = g.[Permission]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberately not reversed: this is a data backfill, and deleting
            // these grants would also strip legitimate ones created after this
            // migration ran. Revoking access is a product decision, not a
            // migration rollback.
        }
    }
}
