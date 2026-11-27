using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M79_IntegrationNetwork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "integration");

            migrationBuilder.CreateTable(
                name: "ExchangePackages",
                schema: "integration",
                columns: table => new
                {
                    PackageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Direction = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandoffId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetVersion = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ManifestJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    PackageVersion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ConnectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangePackages", x => x.PackageId);
                });

            migrationBuilder.CreateTable(
                name: "ExternalSystems",
                schema: "integration",
                columns: table => new
                {
                    ConnectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ConnectorKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ConnectorVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Capabilities = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ConfigJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ConfigVersion = table.Column<int>(type: "int", nullable: false),
                    AuthMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CredentialRef = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    LastSuccessAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastFailureAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalSystems", x => x.ConnectorId);
                });

            migrationBuilder.CreateTable(
                name: "IntegrationJobs",
                schema: "integration",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectorVersion = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PackageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HandoffId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExternalJobId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ResultSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationJobs", x => x.JobId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExchangePackage_Org_Case",
                schema: "integration",
                table: "ExchangePackages",
                columns: new[] { "OrgId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExchangePackage_Org_Created",
                schema: "integration",
                table: "ExchangePackages",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalSystem_Org_Status",
                schema: "integration",
                table: "ExternalSystems",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ExternalSystem_Org_Name",
                schema: "integration",
                table: "ExternalSystems",
                columns: new[] { "OrgId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationJob_Org_Connector",
                schema: "integration",
                table: "IntegrationJobs",
                columns: new[] { "OrgId", "ConnectorId" });

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationJob_Org_Status",
                schema: "integration",
                table: "IntegrationJobs",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_IntegrationJob_Org_Key",
                schema: "integration",
                table: "IntegrationJobs",
                columns: new[] { "OrgId", "IdempotencyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExchangePackages",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "ExternalSystems",
                schema: "integration");

            migrationBuilder.DropTable(
                name: "IntegrationJobs",
                schema: "integration");
        }
    }
}
