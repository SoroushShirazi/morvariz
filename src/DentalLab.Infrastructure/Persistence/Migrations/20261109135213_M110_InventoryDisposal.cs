using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M110_InventoryDisposal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InventoryDisposals",
                schema: "inventory",
                columns: table => new
                {
                    DisposalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ProcessReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryDisposals", x => x.DisposalId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDisposal_Org_Item_Location",
                schema: "inventory",
                table: "InventoryDisposals",
                columns: new[] { "OrgId", "ItemId", "LocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryDisposal_Org_Lot_Created",
                schema: "inventory",
                table: "InventoryDisposals",
                columns: new[] { "OrgId", "LotId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryDisposal_Org_OpKey",
                schema: "inventory",
                table: "InventoryDisposals",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryDisposals",
                schema: "inventory");
        }
    }
}
