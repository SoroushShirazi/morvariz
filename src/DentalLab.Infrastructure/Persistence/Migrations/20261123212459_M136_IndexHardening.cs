// M136: index hardening (additive reads; one subsumed index retired):
// - IX_ProductionTask_Org_Case_Status on cases.ProductionTasks (OrgId, CaseId, Status)
//   serves ProductionTaskStore.SearchAsync case+status filters and CountOpenAsync.
//   It left-prefix-subsumes IX_ProductionTask_Org_Case, which is dropped here so
//   the two never overlap; Down restores it.
// - IX_WebhookDelivery_Status_NextAttempt on integration.WebhookDeliveries
//   (Status, NextAttemptUtc, CreatedAtUtc) serves the cross-org due poll
//   (ListDueAcrossOrgsAsync), which has no OrgId predicate and previously
//   scanned the clustered index (273 logical reads on the QA volume).
// Index builds request ONLINE where the edition supports it (Enterprise /
// Azure / Managed Instance); elsewhere they build OFFLINE. Data and rows are
// untouched; the model snapshot is regenerated from the configurations.

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M136_IndexHardening : Migration
    {
        private const string OnlineGuardedCreate = """
            DECLARE @online nvarchar(3) = CASE
                WHEN CONVERT(int, SERVERPROPERTY('EngineEdition')) IN (3, 5, 8) THEN 'ON'
                ELSE 'OFF' END;
            DECLARE @sql nvarchar(max) = N'__STATEMENT__ WITH (ONLINE = ' + @online + N')';
            EXEC sp_executesql @sql;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductionTask_Org_Case",
                schema: "cases",
                table: "ProductionTasks");

            migrationBuilder.Sql(OnlineGuardedCreate.Replace("__STATEMENT__",
                "CREATE NONCLUSTERED INDEX [IX_WebhookDelivery_Status_NextAttempt] " +
                "ON [integration].[WebhookDeliveries] ([Status], [NextAttemptUtc], [CreatedAtUtc])"));

            migrationBuilder.Sql(OnlineGuardedCreate.Replace("__STATEMENT__",
                "CREATE NONCLUSTERED INDEX [IX_ProductionTask_Org_Case_Status] " +
                "ON [cases].[ProductionTasks] ([OrgId], [CaseId], [Status])"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDelivery_Status_NextAttempt",
                schema: "integration",
                table: "WebhookDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_ProductionTask_Org_Case_Status",
                schema: "cases",
                table: "ProductionTasks");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionTask_Org_Case",
                schema: "cases",
                table: "ProductionTasks",
                columns: new[] { "OrgId", "CaseId" });
        }
    }
}
