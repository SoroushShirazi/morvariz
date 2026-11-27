using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M100_ProductionForecasting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ForecastFeedback",
                schema: "cases",
                columns: table => new
                {
                    FeedbackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Helpful = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastFeedback", x => x.FeedbackId);
                });

            migrationBuilder.CreateTable(
                name: "ForecastRuns",
                schema: "cases",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ScopeKind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HorizonDays = table.Column<int>(type: "int", nullable: false),
                    AsOfUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ModelKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Readiness = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ObservationDays = table.Column<int>(type: "int", nullable: false),
                    SampleSize = table.Column<int>(type: "int", nullable: false),
                    HistoryStartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    HistoryEndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Method = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    MetricsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LimitationsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DedupeKey = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastRuns", x => x.RunId);
                });

            migrationBuilder.CreateTable(
                name: "ForecastScenarios",
                schema: "cases",
                columns: table => new
                {
                    ScenarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    BaselineAsOfUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    InputsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", maxLength: 12000, nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastScenarios", x => x.ScenarioId);
                });

            migrationBuilder.CreateTable(
                name: "ForecastPoints",
                schema: "cases",
                columns: table => new
                {
                    PointId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    PeriodDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SeriesKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PointValue = table.Column<double>(type: "float", nullable: false),
                    LowerValue = table.Column<double>(type: "float", nullable: true),
                    UpperValue = table.Column<double>(type: "float", nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastPoints", x => x.PointId);
                    table.ForeignKey(
                        name: "FK_ForecastPoint_ForecastRun",
                        column: x => x.RunId,
                        principalSchema: "cases",
                        principalTable: "ForecastRuns",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ForecastFeedback_Org_Time",
                schema: "cases",
                table: "ForecastFeedback",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ForecastPoints_RunId",
                schema: "cases",
                table: "ForecastPoints",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "UX_ForecastPoint_Org_Run_Ordinal",
                schema: "cases",
                table: "ForecastPoints",
                columns: new[] { "OrgId", "RunId", "Ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastRun_Org_Scope_Time",
                schema: "cases",
                table: "ForecastRuns",
                columns: new[] { "OrgId", "ScopeKind", "ScopeId", "GeneratedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ForecastRun_Org_Target_Time",
                schema: "cases",
                table: "ForecastRuns",
                columns: new[] { "OrgId", "TargetKey", "GeneratedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_ForecastRun_Org_Dedupe",
                schema: "cases",
                table: "ForecastRuns",
                columns: new[] { "OrgId", "DedupeKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastScenario_Org_Time",
                schema: "cases",
                table: "ForecastScenarios",
                columns: new[] { "OrgId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ForecastFeedback",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "ForecastPoints",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "ForecastScenarios",
                schema: "cases");

            migrationBuilder.DropTable(
                name: "ForecastRuns",
                schema: "cases");
        }
    }
}
