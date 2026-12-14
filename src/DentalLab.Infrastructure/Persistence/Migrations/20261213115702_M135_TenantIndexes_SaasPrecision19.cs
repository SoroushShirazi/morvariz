using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M135_TenantIndexes_SaasPrecision19 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Outbox_Pending",
                schema: "platform",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_Due",
                schema: "platform",
                table: "JobQueueItems");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems");

            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "PlanPrices",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "Payments",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "BillingIntents",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_Pending",
                schema: "platform",
                table: "OutboxMessages",
                columns: new[] { "TenantId", "DispatchedAtUtc", "NextAttemptUtc", "CreatedAtUtc" },
                filter: "[DispatchedAtUtc] IS NULL AND [IsDeadLetter] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Due",
                schema: "platform",
                table: "JobQueueItems",
                columns: new[] { "TenantId", "State", "NextAttemptUtc", "NotBeforeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems",
                columns: new[] { "TenantId", "State", "Priority", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Outbox_Pending",
                schema: "platform",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_Due",
                schema: "platform",
                table: "JobQueueItems");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems");

            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "PlanPrices",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "Payments",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                schema: "saas",
                table: "BillingIntents",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_Pending",
                schema: "platform",
                table: "OutboxMessages",
                columns: new[] { "DispatchedAtUtc", "NextAttemptUtc", "CreatedAtUtc" },
                filter: "[DispatchedAtUtc] IS NULL AND [IsDeadLetter] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Due",
                schema: "platform",
                table: "JobQueueItems",
                columns: new[] { "State", "NextAttemptUtc", "NotBeforeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems",
                columns: new[] { "State", "Priority", "CreatedAtUtc" });
        }
    }
}
