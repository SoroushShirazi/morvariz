using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M132_DeliveryLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeliveryMessages",
                schema: "platform",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TemplateKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RecipientHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    FailureCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryMessages", x => x.MessageId);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryReceipts",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProviderEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReasonCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryReceipts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DeliverySuppressions",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecipientHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ReasonCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliverySuppressions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryMessages_Provider_Message",
                schema: "platform",
                table: "DeliveryMessages",
                columns: new[] { "Provider", "ProviderMessageId" },
                filter: "[ProviderMessageId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryMessages_State_Updated",
                schema: "platform",
                table: "DeliveryMessages",
                columns: new[] { "State", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryMessages_Tenant_Created",
                schema: "platform",
                table: "DeliveryMessages",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryReceipts_Message_Occurred",
                schema: "platform",
                table: "DeliveryReceipts",
                columns: new[] { "MessageId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryReceipts_Provider_Event",
                schema: "platform",
                table: "DeliveryReceipts",
                columns: new[] { "Provider", "ProviderEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySuppressions_Channel_Recipient",
                schema: "platform",
                table: "DeliverySuppressions",
                columns: new[] { "Channel", "RecipientHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySuppressions_Tenant_Created",
                schema: "platform",
                table: "DeliverySuppressions",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            // Additive backfill: preserve the terminal history that already
            // exists in DeliveryLogs so support keeps seeing old outcomes in
            // the new state API. Live queued/sending jobs without a log row
            // remain readable through the status reader's legacy fallback.
            migrationBuilder.Sql(
                """
                INSERT INTO [platform].[DeliveryMessages]
                    ([MessageId], [TenantId], [Channel], [TemplateKey], [RecipientHash],
                     [Priority], [State], [Attempts], [Provider], [ProviderMessageId],
                     [FailureCode], [CreatedAtUtc], [UpdatedAtUtc], [ExpiresAtUtc], [SentAtUtc])
                SELECT
                    [MessageId], [TenantId], [Channel], [TemplateKey], [RecipientHash],
                    [Priority],
                    CASE WHEN [Outcome] = 'Sent' THEN 'Sent' ELSE 'Expired' END,
                    0, NULL, NULL, NULL,
                    [CreatedAtUtc], [SentAtUtc], NULL,
                    CASE WHEN [Outcome] = 'Sent' THEN [SentAtUtc] ELSE NULL END
                FROM [platform].[DeliveryLogs];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryMessages",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "DeliveryReceipts",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "DeliverySuppressions",
                schema: "platform");
        }
    }
}
