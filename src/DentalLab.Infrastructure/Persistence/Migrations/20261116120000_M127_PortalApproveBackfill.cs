using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Phase 71 data backfill (no schema change). <c>portal.approve</c> joined the
    /// portal ceiling after clinic memberships already existed, so their roles were
    /// built from the older ceiling (<c>portal.read</c> + <c>portal.orders.create</c>)
    /// and would 403 on the collaboration decision route while the UI offered the
    /// action. This migration is additive and idempotent:
    /// <list type="bullet">
    /// <item>only roles that already hold <c>portal.read</c> receive the new grant;</item>
    /// <item>only <c>portal.approve</c> (a member of the portal ceiling) is inserted —
    /// no staff permission is ever added and nothing is removed;</item>
    /// <item>the <c>NOT EXISTS</c> guards make a manual re-run harmless.</item>
    /// </list>
    /// Applied by the explicit <c>--migrate</c> installer command (this repository
    /// forbids migration at normal server startup), i.e. after every schema
    /// migration and before the new server begins serving portal traffic.
    /// </summary>
    [DbContext(typeof(OperationsDbContext))]
    [Migration("20261116120000_M127_PortalApproveBackfill")]
    public partial class M127_PortalApproveBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Every role currently granted to a clinic-scoped membership and
            //    already carrying portal.read gets the approval permission. Only a
            //    portal-ceiling permission is inserted; existing grants are kept.
            migrationBuilder.Sql("""
                INSERT INTO [identity].[RolePermissions] ([RoleId], [Permission])
                SELECT DISTINCT g.[RoleId], N'portal.approve'
                FROM [identity].[DentistPortalScopes] s
                INNER JOIN [identity].[MembershipRoleGrants] g
                    ON g.[MembershipId] = s.[MembershipId]
                INNER JOIN [identity].[OrgRoles] r
                    ON r.[RoleId] = g.[RoleId]
                   AND r.[OrgId] = s.[OrgId]
                WHERE EXISTS (
                    SELECT 1
                    FROM [identity].[RolePermissions] p
                    WHERE p.[RoleId] = g.[RoleId]
                      AND p.[Permission] = N'portal.read')
                  AND NOT EXISTS (
                    SELECT 1
                    FROM [identity].[RolePermissions] p2
                    WHERE p2.[RoleId] = g.[RoleId]
                      AND p2.[Permission] = N'portal.approve');
                """);

            // 2. The canonical Dentist role also serves pending clinic invitations
            //    before any scope row exists. Keep it on the current ceiling even
            //    when no membership holds it yet.
            migrationBuilder.Sql("""
                INSERT INTO [identity].[RolePermissions] ([RoleId], [Permission])
                SELECT r.[RoleId], N'portal.approve'
                FROM [identity].[OrgRoles] r
                WHERE r.[Name] = N'Dentist'
                  AND EXISTS (
                    SELECT 1
                    FROM [identity].[RolePermissions] p
                    WHERE p.[RoleId] = r.[RoleId]
                      AND p.[Permission] = N'portal.read')
                  AND NOT EXISTS (
                    SELECT 1
                    FROM [identity].[RolePermissions] p2
                    WHERE p2.[RoleId] = r.[RoleId]
                      AND p2.[Permission] = N'portal.approve');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberately not reversed: this is a data backfill, and deleting
            // portal.approve from every matching role would also strip grants that
            // this migration did not create (including later legitimate ones).
        }
    }
}
