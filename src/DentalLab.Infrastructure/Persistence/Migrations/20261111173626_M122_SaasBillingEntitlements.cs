using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M122_SaasBillingEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillingInterval",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BranchLimit",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CancelAtPeriodEnd",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CurrentPeriodEndUtc",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CurrentPeriodStartUtc",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DunningAttempts",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GraceDays",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GraceEndsAtUtc",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemberLimit",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderRef",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "StorageLimitBytes",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TrialEndsAtUtc",
                schema: "saas",
                table: "SaasSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BillingEvents",
                schema: "saas",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProviderEventId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingEvents", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "BillingIntents",
                schema: "saas",
                columns: table => new
                {
                    CheckoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Interval = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProviderSessionRef = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingIntents", x => x.CheckoutId);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "saas",
                columns: table => new
                {
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckoutId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProviderPaymentId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.PaymentId);
                });

            migrationBuilder.CreateTable(
                name: "PlanChangeRequests",
                schema: "saas",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromPlanCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ToPlanCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EffectiveMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AppliedRevision = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanChangeRequests", x => x.RequestId);
                });

            migrationBuilder.CreateTable(
                name: "PlanPrices",
                schema: "saas",
                columns: table => new
                {
                    PriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Interval = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TrialDays = table.Column<int>(type: "int", nullable: false),
                    GraceDays = table.Column<int>(type: "int", nullable: false),
                    MemberLimit = table.Column<int>(type: "int", nullable: true),
                    BranchLimit = table.Column<int>(type: "int", nullable: true),
                    StorageLimitBytes = table.Column<long>(type: "bigint", nullable: true),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanPrices", x => x.PriceId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SaasSubscription_ProviderRef",
                schema: "saas",
                table: "SaasSubscriptions",
                column: "ProviderRef");

            migrationBuilder.CreateIndex(
                name: "UX_BillingEvent_Provider_Event",
                schema: "saas",
                table: "BillingEvents",
                columns: new[] { "Provider", "ProviderEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingIntent_Org_Time",
                schema: "saas",
                table: "BillingIntents",
                columns: new[] { "OrgId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SaasPayment_Org_Time",
                schema: "saas",
                table: "Payments",
                columns: new[] { "OrgId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_SaasPayment_ProviderRef",
                schema: "saas",
                table: "Payments",
                columns: new[] { "Provider", "ProviderPaymentId" },
                unique: true,
                filter: "[ProviderPaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PlanChange_Org_Time",
                schema: "saas",
                table: "PlanChangeRequests",
                columns: new[] { "OrgId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PlanChange_Status",
                schema: "saas",
                table: "PlanChangeRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PlanPrice_Plan_Interval_Currency_From",
                schema: "saas",
                table: "PlanPrices",
                columns: new[] { "PlanCode", "Interval", "Currency", "EffectiveFromUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BillingEvents",
                schema: "saas");

            migrationBuilder.DropTable(
                name: "BillingIntents",
                schema: "saas");

            migrationBuilder.DropTable(
                name: "Payments",
                schema: "saas");

            migrationBuilder.DropTable(
                name: "PlanChangeRequests",
                schema: "saas");

            migrationBuilder.DropTable(
                name: "PlanPrices",
                schema: "saas");

            migrationBuilder.DropIndex(
                name: "IX_SaasSubscription_ProviderRef",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "BillingInterval",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "BranchLimit",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "CancelAtPeriodEnd",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "CurrentPeriodEndUtc",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "CurrentPeriodStartUtc",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "DunningAttempts",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "GraceDays",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "GraceEndsAtUtc",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "MemberLimit",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "PriceAmount",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "ProviderRef",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "StorageLimitBytes",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropColumn(
                name: "TrialEndsAtUtc",
                schema: "saas",
                table: "SaasSubscriptions");
        }
    }
}
