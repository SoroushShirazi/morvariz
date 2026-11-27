using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M119_CommercialIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "commercial");

            migrationBuilder.AddColumn<string>(
                name: "CommercialSnapshotJson",
                schema: "billing",
                table: "InvoiceLines",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommercialApprovalPolicies",
                schema: "commercial",
                columns: table => new
                {
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Dimension = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Threshold = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialApprovalPolicies", x => x.PolicyId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialApprovals",
                schema: "commercial",
                columns: table => new
                {
                    ApprovalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecidedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialApprovals", x => x.ApprovalId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialContractLines",
                schema: "commercial",
                columns: table => new
                {
                    ContractLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    DiscountPercent = table.Column<decimal>(type: "decimal(7,4)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialContractLines", x => x.ContractLineId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialContracts",
                schema: "commercial",
                columns: table => new
                {
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PriceListId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialContracts", x => x.ContractId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialContractVersions",
                schema: "commercial",
                columns: table => new
                {
                    ContractVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialContractVersions", x => x.ContractVersionId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialDiscounts",
                schema: "commercial",
                columns: table => new
                {
                    DiscountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    MinAmount = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    MinQuantity = table.Column<int>(type: "int", nullable: false),
                    ItemScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CategoryScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ClinicScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Stacking = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialDiscounts", x => x.DiscountId);
                });

            migrationBuilder.CreateTable(
                name: "CommercialPriceHistory",
                schema: "commercial",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ListId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NegotiationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ChangedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommercialPriceHistory", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "NegotiatedPrices",
                schema: "commercial",
                columns: table => new
                {
                    NegotiationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    ContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NegotiatedPrices", x => x.NegotiationId);
                });

            migrationBuilder.CreateTable(
                name: "OrgPriceListAssignments",
                schema: "commercial",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrgPriceListAssignments", x => x.AssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "PriceChangeLines",
                schema: "commercial",
                columns: table => new
                {
                    ChangeLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OldPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    NewPrice = table.Column<decimal>(type: "decimal(19,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceChangeLines", x => x.ChangeLineId);
                });

            migrationBuilder.CreateTable(
                name: "PriceChangeRequests",
                schema: "commercial",
                columns: table => new
                {
                    ChangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AppliedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceChangeRequests", x => x.ChangeId);
                });

            migrationBuilder.CreateTable(
                name: "PriceRules",
                schema: "commercial",
                columns: table => new
                {
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TargetJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ClinicScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceRules", x => x.RuleId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialApprovalPolicy_Org_Dimension",
                schema: "commercial",
                table: "CommercialApprovalPolicies",
                columns: new[] { "OrgId", "Dimension" });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialApproval_Org_Status",
                schema: "commercial",
                table: "CommercialApprovals",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialApproval_Target",
                schema: "commercial",
                table: "CommercialApprovals",
                columns: new[] { "TargetKind", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialContractLine_Contract",
                schema: "commercial",
                table: "CommercialContractLines",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_CommercialContract_Org_Clinic_Status",
                schema: "commercial",
                table: "CommercialContracts",
                columns: new[] { "OrgId", "ClinicId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialContract_Org_Number",
                schema: "commercial",
                table: "CommercialContracts",
                columns: new[] { "OrgId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommercialContractVersion_Contract_Version",
                schema: "commercial",
                table: "CommercialContractVersions",
                columns: new[] { "ContractId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommercialDiscount_Org_Status_From",
                schema: "commercial",
                table: "CommercialDiscounts",
                columns: new[] { "OrgId", "Status", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_CommercialPriceHistory_Org_Item_From",
                schema: "commercial",
                table: "CommercialPriceHistory",
                columns: new[] { "OrgId", "ItemId", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_NegotiatedPrice_Org_Clinic_Item_Status",
                schema: "commercial",
                table: "NegotiatedPrices",
                columns: new[] { "OrgId", "ClinicId", "ItemId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OrgPriceListAssignment_Org_Clinic_From",
                schema: "commercial",
                table: "OrgPriceListAssignments",
                columns: new[] { "OrgId", "ClinicId", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceChangeLine_Change",
                schema: "commercial",
                table: "PriceChangeLines",
                column: "ChangeId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceChange_Org_Status",
                schema: "commercial",
                table: "PriceChangeRequests",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceRule_Org_Status_From",
                schema: "commercial",
                table: "PriceRules",
                columns: new[] { "OrgId", "Status", "ValidFrom" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommercialApprovalPolicies",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialApprovals",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialContractLines",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialContracts",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialContractVersions",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialDiscounts",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "CommercialPriceHistory",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "NegotiatedPrices",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "OrgPriceListAssignments",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "PriceChangeLines",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "PriceChangeRequests",
                schema: "commercial");

            migrationBuilder.DropTable(
                name: "PriceRules",
                schema: "commercial");

            migrationBuilder.DropColumn(
                name: "CommercialSnapshotJson",
                schema: "billing",
                table: "InvoiceLines");
        }
    }
}
