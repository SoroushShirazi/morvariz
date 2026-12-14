using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M13_CaseLineActiveUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_CaseLine_Org_Case_Tooth_Item_Active",
                schema: "cases",
                table: "CaseLines",
                columns: new[] { "OrgId", "CaseId", "Tooth", "CatalogItemId" },
                unique: true,
                filter: "[Status] = 'Active'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CaseLine_Org_Case_Tooth_Item_Active",
                schema: "cases",
                table: "CaseLines");
        }
    }
}
