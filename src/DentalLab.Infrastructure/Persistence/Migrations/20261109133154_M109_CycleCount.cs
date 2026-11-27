using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M109_CycleCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InventoryCountLines",
                schema: "inventory",
                columns: table => new
                {
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpectedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    CountedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    Variance = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CountedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CountedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AdjustmentMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCountLines", x => x.LineId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryCounts",
                schema: "inventory",
                columns: table => new
                {
                    CountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Scope = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BlindCount = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCounts", x => x.CountId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCountLine_Org_Count",
                schema: "inventory",
                table: "InventoryCountLines",
                columns: new[] { "OrgId", "CountId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCountLine_Org_Count_Item_Lot",
                schema: "inventory",
                table: "InventoryCountLines",
                columns: new[] { "OrgId", "CountId", "ItemId", "LotId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCount_Org_Location",
                schema: "inventory",
                table: "InventoryCounts",
                columns: new[] { "OrgId", "LocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCount_Org_Status_Created",
                schema: "inventory",
                table: "InventoryCounts",
                columns: new[] { "OrgId", "Status", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryCountLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryCounts",
                schema: "inventory");
        }
    }
}
