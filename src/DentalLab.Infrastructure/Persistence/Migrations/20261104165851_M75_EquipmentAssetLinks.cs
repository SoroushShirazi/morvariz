using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M75_EquipmentAssetLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquipmentAssetLinks",
                schema: "equipment",
                columns: table => new
                {
                    EquipmentAssetLinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentAssetLinks", x => x.EquipmentAssetLinkId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentAsset_Org_Asset",
                schema: "equipment",
                table: "EquipmentAssetLinks",
                columns: new[] { "OrgId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "UX_EquipmentAsset_Org_Equipment_Asset",
                schema: "equipment",
                table: "EquipmentAssetLinks",
                columns: new[] { "OrgId", "EquipmentId", "AssetId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentAssetLinks",
                schema: "equipment");
        }
    }
}
