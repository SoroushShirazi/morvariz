using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M117_OrganizationBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "branding");

            migrationBuilder.CreateTable(
                name: "OrganizationBrandingPublications",
                schema: "branding",
                columns: table => new
                {
                    PublicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ShortName = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    WelcomeText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PrimaryLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DarkLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompactLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FaviconAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrimaryColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    SecondaryColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    AccentColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    ThemeMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EmailDisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EmailFooterText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EmailUseBrandAccent = table.Column<bool>(type: "bit", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationBrandingPublications", x => x.PublicationId);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationBrandings",
                schema: "branding",
                columns: table => new
                {
                    BrandingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ShortName = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    WelcomeText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PrimaryLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DarkLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompactLogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FaviconAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrimaryColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    SecondaryColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    AccentColor = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    ThemeMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    EmailDisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EmailFooterText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EmailUseBrandAccent = table.Column<bool>(type: "bit", nullable: false),
                    DraftVersion = table.Column<int>(type: "int", nullable: false),
                    PublishedVersion = table.Column<int>(type: "int", nullable: false),
                    PublishedId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationBrandings", x => x.BrandingId);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationDomains",
                schema: "branding",
                columns: table => new
                {
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HostLower = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ChallengeToken = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ChallengeExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastAttemptResult = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DisabledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DisabledReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationDomains", x => x.DomainId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BrandingPublication_Org_Version",
                schema: "branding",
                table: "OrganizationBrandingPublications",
                columns: new[] { "OrgId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationBranding_Org",
                schema: "branding",
                table: "OrganizationBrandings",
                column: "OrgId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDomain_Host",
                schema: "branding",
                table: "OrganizationDomains",
                column: "HostLower",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDomain_Org_Status",
                schema: "branding",
                table: "OrganizationDomains",
                columns: new[] { "OrgId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationBrandingPublications",
                schema: "branding");

            migrationBuilder.DropTable(
                name: "OrganizationBrandings",
                schema: "branding");

            migrationBuilder.DropTable(
                name: "OrganizationDomains",
                schema: "branding");
        }
    }
}
