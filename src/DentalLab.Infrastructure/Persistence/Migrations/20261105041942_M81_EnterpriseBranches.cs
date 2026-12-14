using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M81_EnterpriseBranches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "inventory",
                table: "StockLocations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "inventory",
                table: "StockLocations",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "procurement",
                table: "PurchaseRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LocationId",
                schema: "procurement",
                table: "PurchaseRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "cases",
                table: "Cases",
                type: "uniqueidentifier",
                nullable: true);

            // M46 (since slimmed from the migration list) already added Address/Phone
            // on long-lived databases (Test/Dev still carry them + WorkingHours).
            // Guard them so M81 applies both there and on fresh databases.
            migrationBuilder.Sql(
                "IF COL_LENGTH('org.Branches', 'Address') IS NULL ALTER TABLE [org].[Branches] ADD [Address] nvarchar(500) NULL;");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "org",
                table: "Branches",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactName",
                schema: "org",
                table: "Branches",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.Sql(
                "IF COL_LENGTH('org.Branches', 'Phone') IS NULL ALTER TABLE [org].[Branches] ADD [Phone] nvarchar(50) NULL;");

            migrationBuilder.CreateTable(
                name: "CaseBranchTransfers",
                schema: "cases",
                columns: table => new
                {
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseBranchTransfers", x => x.TransferId);
                });

            migrationBuilder.CreateTable(
                name: "ClinicAgreements",
                schema: "crm",
                columns: table => new
                {
                    AgreementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClinicAgreements", x => x.AgreementId);
                });

            migrationBuilder.CreateTable(
                name: "WorkcellEquipmentLinks",
                schema: "equipment",
                columns: table => new
                {
                    WorkcellEquipmentLinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkcellEquipmentLinks", x => x.WorkcellEquipmentLinkId);
                });

            migrationBuilder.CreateTable(
                name: "Workcells",
                schema: "equipment",
                columns: table => new
                {
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workcells", x => x.WorkcellId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockLocation_Org_Branch",
                schema: "inventory",
                table: "StockLocations",
                columns: new[] { "OrgId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "UX_StockLocation_Org_Code",
                schema: "inventory",
                table: "StockLocations",
                columns: new[] { "OrgId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Case_Org_Branch",
                schema: "cases",
                table: "Cases",
                columns: new[] { "OrgId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "UX_Branch_Org_Code",
                schema: "org",
                table: "Branches",
                columns: new[] { "OrgId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CaseBranchTransfer_Org_Case",
                schema: "cases",
                table: "CaseBranchTransfers",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClinicAgreement_Org_Clinic",
                schema: "crm",
                table: "ClinicAgreements",
                columns: new[] { "OrgId", "ClinicId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkcellEquipment_Org_Equipment",
                schema: "equipment",
                table: "WorkcellEquipmentLinks",
                columns: new[] { "OrgId", "EquipmentId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkcellEquipment_Org_Cell_Equipment",
                schema: "equipment",
                table: "WorkcellEquipmentLinks",
                columns: new[] { "OrgId", "WorkcellId", "EquipmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Workcell_Org_Branch",
                schema: "equipment",
                table: "Workcells",
                columns: new[] { "OrgId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "UX_Workcell_Org_Name",
                schema: "equipment",
                table: "Workcells",
                columns: new[] { "OrgId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseBranchTransfers",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "ClinicAgreements",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "WorkcellEquipmentLinks",
                schema: "equipment");

            migrationBuilder.DropTable(
                name: "Workcells",
                schema: "equipment");

            migrationBuilder.DropIndex(
                name: "IX_StockLocation_Org_Branch",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropIndex(
                name: "UX_StockLocation_Org_Code",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropIndex(
                name: "IX_Case_Org_Branch",
                schema: "cases",
                table: "Cases");

            migrationBuilder.DropIndex(
                name: "UX_Branch_Org_Code",
                schema: "org",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "Code",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "procurement",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "LocationId",
                schema: "procurement",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "cases",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "Address",
                schema: "org",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Code",
                schema: "org",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "ContactName",
                schema: "org",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Phone",
                schema: "org",
                table: "Branches");
        }
    }
}
