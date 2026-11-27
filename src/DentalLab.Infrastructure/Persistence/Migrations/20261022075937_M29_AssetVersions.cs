using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M29_AssetVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SupersedesAssetId",
                schema: "files",
                table: "DigitalAssets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "files",
                table: "DigitalAssets",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "UX_DigitalAsset_Supersedes",
                schema: "files",
                table: "DigitalAssets",
                column: "SupersedesAssetId",
                unique: true,
                filter: "[SupersedesAssetId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_DigitalAsset_Supersedes",
                schema: "files",
                table: "DigitalAssets");

            migrationBuilder.DropColumn(
                name: "SupersedesAssetId",
                schema: "files",
                table: "DigitalAssets");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "files",
                table: "DigitalAssets");
        }
    }
}
