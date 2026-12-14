using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M36_OtpLoginBinding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MobileE164",
                schema: "identity",
                table: "Users",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MobileVerifiedAtUtc",
                schema: "identity",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NationalCodeHash",
                schema: "identity",
                table: "Users",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NationalCodeVerifiedAtUtc",
                schema: "identity",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "OtpChallenges",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "UX_Users_MobileE164",
                schema: "identity",
                table: "Users",
                column: "MobileE164",
                unique: true,
                filter: "[MobileE164] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Users_NationalCodeHash",
                schema: "identity",
                table: "Users",
                column: "NationalCodeHash",
                unique: true,
                filter: "[NationalCodeHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Users_MobileE164",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Users_NationalCodeHash",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MobileE164",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MobileVerifiedAtUtc",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NationalCodeHash",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NationalCodeVerifiedAtUtc",
                schema: "identity",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "OtpChallenges");
        }
    }
}
