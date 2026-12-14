using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M131_DeliveryBroker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Priority",
                schema: "platform",
                table: "JobQueueItems",
                type: "int",
                nullable: false,
                defaultValue: 50);

            migrationBuilder.CreateTable(
                name: "DeliveryLogs",
                schema: "platform",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TemplateKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RecipientHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SentAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryLogs", x => x.MessageId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems",
                columns: new[] { "State", "Priority", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Delivery_Tenant_Created",
                schema: "platform",
                table: "DeliveryLogs",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Delivery_Throttle",
                schema: "platform",
                table: "DeliveryLogs",
                columns: new[] { "Channel", "RecipientHash", "SentAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryLogs",
                schema: "platform");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_Priority",
                schema: "platform",
                table: "JobQueueItems");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "platform",
                table: "JobQueueItems");
        }
    }
}
