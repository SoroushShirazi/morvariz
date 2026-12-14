using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M92_MeshDerivedAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MeshDerivedAssets",
                schema: "files",
                columns: table => new
                {
                    DerivedId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceVersion = table.Column<int>(type: "int", nullable: false),
                    AnalysisId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DerivedAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DerivedVersion = table.Column<int>(type: "int", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AlgorithmVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RemovedTriangleCount = table.Column<int>(type: "int", nullable: false),
                    RemainingTriangleCount = table.Column<int>(type: "int", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeshDerivedAssets", x => x.DerivedId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MeshDerived_Org_Analysis",
                schema: "files",
                table: "MeshDerivedAssets",
                columns: new[] { "OrgId", "AnalysisId" });

            migrationBuilder.CreateIndex(
                name: "IX_MeshDerived_Org_Source",
                schema: "files",
                table: "MeshDerivedAssets",
                columns: new[] { "OrgId", "SourceAssetId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MeshDerivedAssets",
                schema: "files");
        }
    }
}
