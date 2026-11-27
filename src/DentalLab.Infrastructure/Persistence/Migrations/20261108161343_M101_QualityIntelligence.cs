using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M101_QualityIntelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QualityInsights",
                schema: "quality",
                columns: table => new
                {
                    InsightId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsightKey = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ScopeLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MethodVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    State = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LinkedNcrId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EvidenceJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    FirstDetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastDetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityInsights", x => x.InsightId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QualityInsight_Org_State_Updated",
                schema: "quality",
                table: "QualityInsights",
                columns: new[] { "OrgId", "State", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_QualityInsight_Org_Key",
                schema: "quality",
                table: "QualityInsights",
                columns: new[] { "OrgId", "InsightKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QualityInsights",
                schema: "quality");
        }
    }
}
