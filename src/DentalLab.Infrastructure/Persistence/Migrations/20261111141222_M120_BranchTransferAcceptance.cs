using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M120_BranchTransferAcceptance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedAtUtc",
                schema: "cases",
                table: "CaseBranchTransfers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DecidedByMembershipId",
                schema: "cases",
                table: "CaseBranchTransfers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecisionReason",
                schema: "cases",
                table: "CaseBranchTransfers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "cases",
                table: "CaseBranchTransfers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DecidedAtUtc",
                schema: "cases",
                table: "CaseBranchTransfers");

            migrationBuilder.DropColumn(
                name: "DecidedByMembershipId",
                schema: "cases",
                table: "CaseBranchTransfers");

            migrationBuilder.DropColumn(
                name: "DecisionReason",
                schema: "cases",
                table: "CaseBranchTransfers");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "cases",
                table: "CaseBranchTransfers");
        }
    }
}
