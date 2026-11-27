using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M77_DentalPrescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                schema: "inventory",
                table: "StockMovements",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiryDate",
                schema: "inventory",
                table: "Reservations",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Manufacturer",
                schema: "inventory",
                table: "InventoryItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManufacturerProductCode",
                schema: "inventory",
                table: "InventoryItems",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "CalibrationDueAt",
                schema: "equipment",
                table: "Equipment",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CalibrationNote",
                schema: "equipment",
                table: "Equipment",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastCalibrationAt",
                schema: "equipment",
                table: "Equipment",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceRevisionNumber",
                schema: "cases",
                table: "DesignHandoffs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumberingSystem",
                schema: "cases",
                table: "Cases",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "FDI");

            migrationBuilder.AddColumn<string>(
                name: "Tooth",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImplantComponentRef",
                schema: "cases",
                table: "CaseLines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImplantSystem",
                schema: "cases",
                table: "CaseLines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProsthesisGroupId",
                schema: "cases",
                table: "CaseLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShadeSystem",
                schema: "cases",
                table: "CaseLines",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UnitRole",
                schema: "cases",
                table: "CaseLines",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InspectionObservations",
                schema: "cases",
                columns: table => new
                {
                    ObservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Item = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ObservedValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Result = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    EvidenceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InspectorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionObservations", x => x.ObservationId);
                });

            migrationBuilder.CreateTable(
                name: "ProductionOperations",
                schema: "cases",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperatorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionOperations", x => x.OperationId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseLine_Org_Group",
                schema: "cases",
                table: "CaseLines",
                columns: new[] { "OrgId", "ProsthesisGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionObservation_Org_Inspection",
                schema: "cases",
                table: "InspectionObservations",
                columns: new[] { "OrgId", "InspectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionOperation_Org_Equipment",
                schema: "cases",
                table: "ProductionOperations",
                columns: new[] { "OrgId", "EquipmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionOperation_Org_Task",
                schema: "cases",
                table: "ProductionOperations",
                columns: new[] { "OrgId", "TaskId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionObservations",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "ProductionOperations",
                schema: "cases");

            migrationBuilder.DropIndex(
                name: "IX_CaseLine_Org_Group",
                schema: "cases",
                table: "CaseLines");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                schema: "inventory",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "Manufacturer",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "ManufacturerProductCode",
                schema: "inventory",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "CalibrationDueAt",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "CalibrationNote",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "LastCalibrationAt",
                schema: "equipment",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "SourceRevisionNumber",
                schema: "cases",
                table: "DesignHandoffs");

            migrationBuilder.DropColumn(
                name: "NumberingSystem",
                schema: "cases",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "Tooth",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "ImplantComponentRef",
                schema: "cases",
                table: "CaseLines");

            migrationBuilder.DropColumn(
                name: "ImplantSystem",
                schema: "cases",
                table: "CaseLines");

            migrationBuilder.DropColumn(
                name: "ProsthesisGroupId",
                schema: "cases",
                table: "CaseLines");

            migrationBuilder.DropColumn(
                name: "ShadeSystem",
                schema: "cases",
                table: "CaseLines");

            migrationBuilder.DropColumn(
                name: "UnitRole",
                schema: "cases",
                table: "CaseLines");
        }
    }
}
