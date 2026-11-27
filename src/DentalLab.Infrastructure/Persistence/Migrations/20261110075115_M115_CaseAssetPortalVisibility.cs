using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M115_CaseAssetPortalVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PortalVisible",
                schema: "files",
                table: "CaseAssetLinks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Feature 37 compatibility: links created before the explicit flag were
            // already exposed by the Feature 36 portal, so preserve that visibility.
            // New laboratory uploads default to internal (false); clinic uploads set true.
            migrationBuilder.Sql(
                "UPDATE [files].[CaseAssetLinks] SET [PortalVisible] = 1;");

            migrationBuilder.CreateIndex(
                name: "IX_CaseAssetLink_Org_Case_Portal",
                schema: "files",
                table: "CaseAssetLinks",
                columns: new[] { "OrgId", "CaseId", "PortalVisible" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CaseAssetLink_Org_Case_Portal",
                schema: "files",
                table: "CaseAssetLinks");

            migrationBuilder.DropColumn(
                name: "PortalVisible",
                schema: "files",
                table: "CaseAssetLinks");
        }
    }
}
