using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M108_SmartInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ConversionId",
                schema: "inventory",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EnteredQuantity",
                schema: "inventory",
                table: "StockMovements",
                type: "decimal(19,4)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnteredUnit",
                schema: "inventory",
                table: "StockMovements",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                schema: "inventory",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsQuarantine",
                schema: "inventory",
                table: "StockLocations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LocationType",
                schema: "inventory",
                table: "StockLocations",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "General");

            migrationBuilder.AddColumn<Guid>(
                name: "ParentLocationId",
                schema: "inventory",
                table: "StockLocations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LotId",
                schema: "inventory",
                table: "Reservations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                schema: "inventory",
                table: "InventoryItems",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ItemStatus",
                schema: "inventory",
                table: "InventoryItems",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<bool>(
                name: "RequiresExpiry",
                schema: "inventory",
                table: "InventoryItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresInspection",
                schema: "inventory",
                table: "InventoryItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TrackingMode",
                schema: "inventory",
                table: "InventoryItems",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.CreateTable(
                name: "InventoryLots",
                schema: "inventory",
                columns: table => new
                {
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SupplierLot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ManufacturerLot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PurchaseOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceiptMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitialLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    InspectionRequired = table.Column<bool>(type: "bit", nullable: false),
                    ManufactureDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryLots", x => x.LotId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryUnitConversions",
                schema: "inventory",
                columns: table => new
                {
                    ConversionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ToUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Factor = table.Column<decimal>(type: "decimal(19,6)", nullable: false),
                    Approved = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryUnitConversions", x => x.ConversionId);
                });

            migrationBuilder.CreateTable(
                name: "MaterialIssues",
                schema: "inventory",
                columns: table => new
                {
                    IssueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IssuedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialIssues", x => x.IssueId);
                });

            migrationBuilder.CreateTable(
                name: "MaterialIssueTransactions",
                schema: "inventory",
                columns: table => new
                {
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DestinationLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialIssueTransactions", x => x.TransactionId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovement_Org_Lot_Time",
                schema: "inventory",
                table: "StockMovements",
                columns: new[] { "OrgId", "LotId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockLocation_Org_Parent",
                schema: "inventory",
                table: "StockLocations",
                columns: new[] { "OrgId", "ParentLocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockLocation_Org_Quarantine",
                schema: "inventory",
                table: "StockLocations",
                columns: new[] { "OrgId", "IsQuarantine" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservation_Org_Item_Lot_Status",
                schema: "inventory",
                table: "Reservations",
                columns: new[] { "OrgId", "ItemId", "LotId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryItem_Org_Tracking",
                schema: "inventory",
                table: "InventoryItems",
                columns: new[] { "OrgId", "TrackingMode" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryItem_Org_Barcode",
                schema: "inventory",
                table: "InventoryItems",
                columns: new[] { "OrgId", "Barcode" },
                unique: true,
                filter: "[Barcode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLot_Org_Item_Status_Expiry",
                schema: "inventory",
                table: "InventoryLots",
                columns: new[] { "OrgId", "ItemId", "Status", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLot_Org_PurchaseOrder",
                schema: "inventory",
                table: "InventoryLots",
                columns: new[] { "OrgId", "PurchaseOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLot_Org_Supplier",
                schema: "inventory",
                table: "InventoryLots",
                columns: new[] { "OrgId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryLot_Org_Item_Lot",
                schema: "inventory",
                table: "InventoryLots",
                columns: new[] { "OrgId", "ItemId", "LotNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryConversion_Org_Item_Approved",
                schema: "inventory",
                table: "InventoryUnitConversions",
                columns: new[] { "OrgId", "ItemId", "Approved", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryConversion_Org_Item_From_To_FromDate",
                schema: "inventory",
                table: "InventoryUnitConversions",
                columns: new[] { "OrgId", "ItemId", "FromUnit", "ToUnit", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssue_Org_Case",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssue_Org_Item_Issued",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "ItemId", "IssuedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssue_Org_Lot_Status",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "LotId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssue_Org_Reservation",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "ReservationId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssue_Org_Task",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "TaskId" });

            migrationBuilder.CreateIndex(
                name: "UX_MaterialIssue_Org_OpKey",
                schema: "inventory",
                table: "MaterialIssues",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssueTx_Org_Issue_At",
                schema: "inventory",
                table: "MaterialIssueTransactions",
                columns: new[] { "OrgId", "IssueId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialIssueTx_Org_Movement",
                schema: "inventory",
                table: "MaterialIssueTransactions",
                columns: new[] { "OrgId", "MovementId" });

            migrationBuilder.CreateIndex(
                name: "UX_MaterialIssueTx_Org_OpKey",
                schema: "inventory",
                table: "MaterialIssueTransactions",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryLots",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryUnitConversions",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "MaterialIssues",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "MaterialIssueTransactions",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_StockMovement_Org_Lot_Time",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockLocation_Org_Parent",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropIndex(
                name: "IX_StockLocation_Org_Quarantine",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropIndex(
                name: "IX_Reservation_Org_Item_Lot_Status",
                schema: "inventory",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryItem_Org_Tracking",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropIndex(
                name: "UX_InventoryItem_Org_Barcode",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "ConversionId",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "EnteredQuantity",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "EnteredUnit",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "LotId",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "IsQuarantine",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "LocationType",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "ParentLocationId",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "LotId",
                schema: "inventory",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "Barcode",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "ItemStatus",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "RequiresExpiry",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "RequiresInspection",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "TrackingMode",
                schema: "inventory",
                table: "InventoryItems");
        }
    }
}
