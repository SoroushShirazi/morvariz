using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M136_BranchStockPinFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CaseDesignPin_Case",
                schema: "cases",
                table: "CaseDesignPins");

            migrationBuilder.CreateIndex(
                name: "UX_CaseDesignPin_Case",
                schema: "cases",
                table: "CaseDesignPins",
                columns: new[] { "OrgId", "CaseId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CaseDesignPin_Case",
                schema: "cases",
                table: "CaseDesignPins");

            migrationBuilder.CreateIndex(
                name: "UX_CaseDesignPin_Case",
                schema: "cases",
                table: "CaseDesignPins",
                column: "CaseId",
                unique: true);
        }
    }
}
