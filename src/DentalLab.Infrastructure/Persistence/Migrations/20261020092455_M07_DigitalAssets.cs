using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M07_DigitalAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "files");

            migrationBuilder.CreateTable(
                name: "CaseAssetLinks",
                schema: "files",
                columns: table => new
                {
                    CaseAssetLinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseAssetLinks", x => x.CaseAssetLinkId);
                });

            migrationBuilder.CreateTable(
                name: "DigitalAssets",
                schema: "files",
                columns: table => new
                {
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    UploadedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DigitalAssets", x => x.AssetId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CaseAssetLink_Org_Asset",
                schema: "files",
                table: "CaseAssetLinks",
                columns: new[] { "OrgId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "UX_CaseAssetLink_Org_Case_Asset",
                schema: "files",
                table: "CaseAssetLinks",
                columns: new[] { "OrgId", "CaseId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DigitalAsset_Org_State_Time",
                schema: "files",
                table: "DigitalAssets",
                columns: new[] { "OrgId", "IsDeleted", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_DigitalAsset_StorageKey",
                schema: "files",
                table: "DigitalAssets",
                column: "StorageKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseAssetLinks",
                schema: "files");

            migrationBuilder.DropTable(
                name: "DigitalAssets",
                schema: "files");
        }
    }
}
