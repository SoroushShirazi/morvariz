using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M22_CaseNoteTimeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AttachmentAssetId",
                schema: "cases",
                table: "CaseNotes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "cases",
                table: "CaseNotes",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Message");

            migrationBuilder.AddColumn<Guid>(
                name: "ReplyToNoteId",
                schema: "cases",
                table: "CaseNotes",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentAssetId",
                schema: "cases",
                table: "CaseNotes");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "cases",
                table: "CaseNotes");

            migrationBuilder.DropColumn(
                name: "ReplyToNoteId",
                schema: "cases",
                table: "CaseNotes");
        }
    }
}
