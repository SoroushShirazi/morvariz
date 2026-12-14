using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M125_SaasBillingHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_SaasSubscription_ExternalRef",
                schema: "saas",
                table: "SaasSubscriptions",
                column: "ExternalRef",
                filter: "[ExternalRef] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SaasPayment_OccurredAt",
                schema: "saas",
                table: "Payments",
                column: "OccurredAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SaasSubscription_ExternalRef",
                schema: "saas",
                table: "SaasSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_SaasPayment_OccurredAt",
                schema: "saas",
                table: "Payments");
        }
    }
}
