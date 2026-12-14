using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M126_PartnerIntegrationHub : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SecretCreatedAtUtc",
                schema: "integration",
                table: "WebhookSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SecretVersion",
                schema: "integration",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "IntegrationActivities",
                schema: "integration",
                columns: table => new
                {
                    ActivityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CredentialId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Method = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    ErrorCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationActivities", x => x.ActivityId);
                });

            migrationBuilder.CreateTable(
                name: "WebhookDeliveryAttempts",
                schema: "integration",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    FailureCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FinishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookDeliveryAttempts", x => x.AttemptId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationActivity_Org_Partner_Time",
                schema: "integration",
                table: "IntegrationActivities",
                columns: new[] { "OrgId", "PartnerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationActivity_Org_Time",
                schema: "integration",
                table: "IntegrationActivities",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryAttempt_Org_Delivery",
                schema: "integration",
                table: "WebhookDeliveryAttempts",
                columns: new[] { "OrgId", "DeliveryId" });

            migrationBuilder.CreateIndex(
                name: "UX_DeliveryAttempt_Delivery_Number",
                schema: "integration",
                table: "WebhookDeliveryAttempts",
                columns: new[] { "DeliveryId", "AttemptNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IntegrationActivities",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "WebhookDeliveryAttempts",
                schema: "integration");

            migrationBuilder.DropColumn(
                name: "SecretCreatedAtUtc",
                schema: "integration",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "SecretVersion",
                schema: "integration",
                table: "WebhookSubscriptions");
        }
    }
}
