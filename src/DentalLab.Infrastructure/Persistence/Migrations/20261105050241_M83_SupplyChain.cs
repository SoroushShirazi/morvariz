using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M83_SupplyChain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalEvidence",
                schema: "procurement",
                table: "Suppliers",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovalScope",
                schema: "procurement",
                table: "Suppliers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                schema: "procurement",
                table: "Suppliers",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ApprovedAtUtc",
                schema: "procurement",
                table: "Suppliers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByMembershipId",
                schema: "procurement",
                table: "Suppliers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "procurement",
                table: "Suppliers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "procurement",
                table: "Suppliers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReceivingDiscrepancies",
                schema: "procurement",
                columns: table => new
                {
                    DiscrepancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Observed = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Expected = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReceivingDiscrepancies", x => x.DiscrepancyId);
                });

            migrationBuilder.CreateTable(
                name: "SupplierProducts",
                schema: "procurement",
                columns: table => new
                {
                    SupplierProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManufacturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupplierCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OrderingUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    PackSize = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    LastPrice = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierProducts", x => x.SupplierProductId);
                });

            migrationBuilder.CreateIndex(
                name: "UX_Supplier_Org_Code",
                schema: "procurement",
                table: "Suppliers",
                columns: new[] { "OrgId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Discrepancy_Org_Line",
                schema: "procurement",
                table: "ReceivingDiscrepancies",
                columns: new[] { "OrgId", "LineId" });

            migrationBuilder.CreateIndex(
                name: "IX_Discrepancy_Org_Order",
                schema: "procurement",
                table: "ReceivingDiscrepancies",
                columns: new[] { "OrgId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierProduct_Org_Item",
                schema: "procurement",
                table: "SupplierProducts",
                columns: new[] { "OrgId", "ItemId" });

            migrationBuilder.CreateIndex(
                name: "UX_SupplierProduct_Org_Supplier_Code",
                schema: "procurement",
                table: "SupplierProducts",
                columns: new[] { "OrgId", "SupplierId", "SupplierCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReceivingDiscrepancies",
                schema: "procurement");

            migrationBuilder.DropTable(
                name: "SupplierProducts",
                schema: "procurement");

            migrationBuilder.DropIndex(
                name: "UX_Supplier_Org_Code",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ApprovalEvidence",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ApprovalScope",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "ApprovedByMembershipId",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "procurement",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "Code",
                schema: "procurement",
                table: "Suppliers");
        }
    }
}
