// M133: commercial line uniqueness (additive only).
// - IX_ContractLine_Contract_Item on (ContractId, ItemId) unique: backs the
//   UpsertContractLine read-then-write so concurrent inserts for the same item
//   fail closed (409) instead of silently duplicating a contract term.
// - IX_PriceChangeLine_Change_Item on (ChangeId, ItemId) unique: backs the
//   in-service distinct-item validation so a raced double-add cannot create
//   two rows for one catalog item in a single change request.
// No columns, tables, or existing indexes are altered or dropped.

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(OperationsDbContext))]
    [Migration("20261123120000_M133_CommercialLineUniques")]
    public partial class M133_CommercialLineUniques : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ContractLine_Contract_Item",
                schema: "commercial",
                table: "CommercialContractLines",
                columns: new[] { "ContractId", "ItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceChangeLine_Change_Item",
                schema: "commercial",
                table: "PriceChangeLines",
                columns: new[] { "ChangeId", "ItemId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ContractLine_Contract_Item",
                schema: "commercial",
                table: "CommercialContractLines");

            migrationBuilder.DropIndex(
                name: "IX_PriceChangeLine_Change_Item",
                schema: "commercial",
                table: "PriceChangeLines");
        }
    }
}
