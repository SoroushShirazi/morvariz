using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M113_CapaEffectiveness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EffectivenessResult",
                schema: "quality",
                table: "CorrectiveActions",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EffectivenessReviewId",
                schema: "quality",
                table: "CorrectiveActions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EffectivenessReviewedAtUtc",
                schema: "quality",
                table: "CorrectiveActions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CapaEffectivenessReviews",
                schema: "quality",
                columns: table => new
                {
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    WindowStart = table.Column<DateOnly>(type: "date", nullable: false),
                    WindowEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    EvidenceAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaEffectivenessReviews", x => x.ReviewId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CapaEffectiveness_Org_Action_Time",
                schema: "quality",
                table: "CapaEffectivenessReviews",
                columns: new[] { "OrgId", "ActionId", "ReviewedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CapaEffectivenessReviews",
                schema: "quality");

            migrationBuilder.DropColumn(
                name: "EffectivenessResult",
                schema: "quality",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "EffectivenessReviewId",
                schema: "quality",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "EffectivenessReviewedAtUtc",
                schema: "quality",
                table: "CorrectiveActions");
        }
    }
}
