using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M78_KnowledgePlatform : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "knowledge");

            migrationBuilder.CreateTable(
                name: "KnowledgeProducts",
                schema: "knowledge",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManufacturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Family = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProductCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CatalogNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DeclaredForm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DeclaredDimensions = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    InternalItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KnowledgeProducts", x => x.ProductId);
                });

            migrationBuilder.CreateTable(
                name: "Manufacturers",
                schema: "knowledge",
                columns: table => new
                {
                    ManufacturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TradingName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SupportChannel = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Manufacturers", x => x.ManufacturerId);
                });

            migrationBuilder.CreateTable(
                name: "TechDocLinks",
                schema: "knowledge",
                columns: table => new
                {
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechDocLinks", x => x.LinkId);
                });

            migrationBuilder.CreateTable(
                name: "TechDocRevisions",
                schema: "knowledge",
                columns: table => new
                {
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExternalUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RetrievedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublicationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Verification = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    VerifiedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LicenseNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SupersedesRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechDocRevisions", x => x.RevisionId);
                });

            migrationBuilder.CreateTable(
                name: "TechDocSteps",
                schema: "knowledge",
                columns: table => new
                {
                    StepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechDocSteps", x => x.StepId);
                });

            migrationBuilder.CreateTable(
                name: "TechDocuments",
                schema: "knowledge",
                columns: table => new
                {
                    DocId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Access = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CurrentRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersedesDocId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechDocuments", x => x.DocId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeProduct_Org_Code",
                schema: "knowledge",
                table: "KnowledgeProducts",
                columns: new[] { "OrgId", "ProductCode" });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeProduct_Org_Manufacturer",
                schema: "knowledge",
                table: "KnowledgeProducts",
                columns: new[] { "OrgId", "ManufacturerId" });

            migrationBuilder.CreateIndex(
                name: "UX_KnowledgeProduct_Org_Manufacturer_Name",
                schema: "knowledge",
                table: "KnowledgeProducts",
                columns: new[] { "OrgId", "ManufacturerId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Manufacturer_Org_Name",
                schema: "knowledge",
                table: "Manufacturers",
                columns: new[] { "OrgId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechDocLink_Org_Doc",
                schema: "knowledge",
                table: "TechDocLinks",
                columns: new[] { "OrgId", "DocId" });

            migrationBuilder.CreateIndex(
                name: "IX_TechDocLink_Org_Target",
                schema: "knowledge",
                table: "TechDocLinks",
                columns: new[] { "OrgId", "TargetKind", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "UX_TechDocLink_Org_Doc_Target",
                schema: "knowledge",
                table: "TechDocLinks",
                columns: new[] { "OrgId", "DocId", "TargetKind", "TargetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechDocRevision_Org_Asset",
                schema: "knowledge",
                table: "TechDocRevisions",
                columns: new[] { "OrgId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "UX_TechDocRevision_Org_Doc_Number",
                schema: "knowledge",
                table: "TechDocRevisions",
                columns: new[] { "OrgId", "DocId", "RevisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TechDocStep_Org_Revision_Position",
                schema: "knowledge",
                table: "TechDocSteps",
                columns: new[] { "OrgId", "RevisionId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechDoc_Org_Status",
                schema: "knowledge",
                table: "TechDocuments",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TechDoc_Org_Type",
                schema: "knowledge",
                table: "TechDocuments",
                columns: new[] { "OrgId", "Type" });

            migrationBuilder.CreateIndex(
                name: "UX_TechDoc_Org_Title_Type",
                schema: "knowledge",
                table: "TechDocuments",
                columns: new[] { "OrgId", "Title", "Type" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KnowledgeProducts",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "Manufacturers",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "TechDocLinks",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "TechDocRevisions",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "TechDocSteps",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "TechDocuments",
                schema: "knowledge");
        }
    }
}
