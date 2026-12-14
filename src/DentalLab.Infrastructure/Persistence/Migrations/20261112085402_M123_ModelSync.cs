using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M123_ModelSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "BillingInterval",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BranchLimit",
                schema: "saas",
                table: "BillingIntents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GraceDays",
                schema: "saas",
                table: "BillingIntents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MemberLimit",
                schema: "saas",
                table: "BillingIntents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PriceId",
                schema: "saas",
                table: "BillingIntents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "StorageLimitBytes",
                schema: "saas",
                table: "BillingIntents",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrialDays",
                schema: "saas",
                table: "BillingIntents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_SaasSubscription_Status_Org_Revision",
                schema: "saas",
                table: "SaasSubscriptions",
                columns: new[] { "Status", "OrgId", "Revision" });

            migrationBuilder.CreateIndex(
                name: "IX_BillingEvent_Received",
                schema: "saas",
                table: "BillingEvents",
                column: "ReceivedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SaasSubscription_Status_Org_Revision",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_BillingEvent_Received",
                schema: "saas",
                table: "BillingEvents");

            migrationBuilder.DropColumn(
                name: "BranchLimit",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.DropColumn(
                name: "GraceDays",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.DropColumn(
                name: "MemberLimit",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.DropColumn(
                name: "PriceId",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.DropColumn(
                name: "StorageLimitBytes",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.DropColumn(
                name: "TrialDays",
                schema: "saas",
                table: "BillingIntents");

            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(3)",
                oldMaxLength: 3,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "BillingInterval",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(16)",
                oldMaxLength: 16,
                oldNullable: true);
        }
    }
}
