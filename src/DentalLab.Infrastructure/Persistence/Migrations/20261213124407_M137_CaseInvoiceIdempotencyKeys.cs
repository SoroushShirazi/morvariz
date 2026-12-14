using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M137_CaseInvoiceIdempotencyKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                schema: "billing",
                table: "Invoices",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                schema: "cases",
                table: "Cases",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Invoice_Org_Key",
                schema: "billing",
                table: "Invoices",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Case_Org_Key",
                schema: "cases",
                table: "Cases",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Invoice_Org_Key",
                schema: "billing",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "UX_Case_Org_Key",
                schema: "cases",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                schema: "billing",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                schema: "cases",
                table: "Cases");
        }
    }
}
