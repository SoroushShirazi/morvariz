using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M114_CustomerAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerAccountEvents",
                schema: "crm",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FromValue = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ToValue = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAccountEvents", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "CustomerAccounts",
                schema: "crm",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CustomerCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VerificationState = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    OwnerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActivatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAccounts", x => x.AccountId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccountEvent_Org_Account_Time",
                schema: "crm",
                table: "CustomerAccountEvents",
                columns: new[] { "OrgId", "AccountId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccount_Org_Owner",
                schema: "crm",
                table: "CustomerAccounts",
                columns: new[] { "OrgId", "OwnerMembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAccount_Org_Status",
                schema: "crm",
                table: "CustomerAccounts",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_CustomerAccount_Org_Clinic",
                schema: "crm",
                table: "CustomerAccounts",
                columns: new[] { "OrgId", "ClinicId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_CustomerAccount_Org_Code",
                schema: "crm",
                table: "CustomerAccounts",
                columns: new[] { "OrgId", "CustomerCode" },
                unique: true,
                filter: "[CustomerCode] IS NOT NULL");

            // Phase 36 legacy backfill: every existing clinic already represents a
            // customer identity. The profile derives lifecycle from the clinic's
            // active flag; verification stays Unverified and no activation date or
            // actor is invented. New clinics receive a profile in the creation
            // unit of work (Onboarding).
            migrationBuilder.Sql("""
                INSERT INTO [crm].[CustomerAccounts]
                    ([AccountId], [OrgId], [ClinicId], [AccountType], [CustomerCode],
                     [Status], [VerificationState], [OwnerMembershipId], [ActivatedAtUtc],
                     [CreatedByMembershipId], [CreatedAtUtc], [UpdatedAtUtc])
                SELECT NEWID(), c.[OrgId], c.[ClinicId], 'Clinic', NULL,
                       CASE WHEN c.[IsActive] = 1 THEN 'Active' ELSE 'Closed' END,
                       'Unverified', NULL, NULL, NULL, c.[CreatedAtUtc], c.[CreatedAtUtc]
                FROM [crm].[Clinics] c
                WHERE NOT EXISTS (
                    SELECT 1 FROM [crm].[CustomerAccounts] a
                    WHERE a.[OrgId] = c.[OrgId] AND a.[ClinicId] = c.[ClinicId]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerAccountEvents",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "CustomerAccounts",
                schema: "crm");
        }
    }
}
