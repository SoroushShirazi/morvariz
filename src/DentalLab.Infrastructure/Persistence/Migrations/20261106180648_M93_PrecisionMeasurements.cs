using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M93_PrecisionMeasurements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AlgorithmVersion",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnchorsJson",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ArchivedAtUtc",
                schema: "studio",
                table: "CaseMeasurements",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AssetVersion",
                schema: "studio",
                table: "CaseMeasurements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoordinateSpace",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "mesh-local");

            migrationBuilder.AddColumn<string>(
                name: "FeatureKey",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "euclidean-3d");

            migrationBuilder.AddColumn<string>(
                name: "Note",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResultDetailJson",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ResultValue",
                schema: "studio",
                table: "CaseMeasurements",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceSha256",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "distance");

            migrationBuilder.AddColumn<string>(
                name: "UnitLabel",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "coordinate units");

            migrationBuilder.AddColumn<string>(
                name: "UnitState",
                schema: "studio",
                table: "CaseMeasurements",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "unknown");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlgorithmVersion",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "AnchorsJson",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "ArchivedAtUtc",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "AssetVersion",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "CoordinateSpace",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "FeatureKey",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "Method",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "Note",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "ResultDetailJson",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "ResultValue",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "SourceSha256",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "Type",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "UnitLabel",
                schema: "studio",
                table: "CaseMeasurements");

            migrationBuilder.DropColumn(
                name: "UnitState",
                schema: "studio",
                table: "CaseMeasurements");
        }
    }
}
