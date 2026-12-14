using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M95_ModelComparison : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MeshComparisons",
                schema: "files",
                columns: table => new
                {
                    ComparisonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceVersion = table.Column<int>(type: "int", nullable: false),
                    ReferenceSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ReferenceFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    TargetAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetVersion = table.Column<int>(type: "int", nullable: false),
                    TargetSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TargetFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Compatibility = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AlgorithmVersion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ConfigurationHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ConfigurationJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    FileJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StructureJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GeometryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FindingsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeshComparisons", x => x.ComparisonId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MeshComparison_Org_Target_Time",
                schema: "files",
                table: "MeshComparisons",
                columns: new[] { "OrgId", "TargetAssetId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MeshComparison_Reuse",
                schema: "files",
                table: "MeshComparisons",
                columns: new[] { "OrgId", "ReferenceAssetId", "TargetAssetId", "ReferenceSha256", "TargetSha256", "AlgorithmVersion", "ConfigurationHash" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MeshComparisons",
                schema: "files");
        }
    }
}
