using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M94_PrecisionCompleteness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PathJson",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MeasurementUnitDeclarations",
                schema: "studio",
                columns: table => new
                {
                    DeclarationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetVersion = table.Column<int>(type: "int", nullable: false),
                    SourceSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    UnitState = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DeclaredByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeclaredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeasurementUnitDeclarations", x => x.DeclarationId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MeasurementUnit_Org_Asset_Version_Sha",
                schema: "studio",
                table: "MeasurementUnitDeclarations",
                columns: new[] { "OrgId", "AssetId", "AssetVersion", "SourceSha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MeasurementUnitDeclarations",
                schema: "studio");

            migrationBuilder.DropColumn(
                name: "PathJson",
                schema: "studio",
                table: "CaseMeasurements");
        }
    }
}
