// M128: email OTP channel on the shared challenge table. Additive only:
// - OtpChallenges.Email (nullable nvarchar(320)) carries the normalized
//   lowercase address for purpose="email-login" rows. Mobile rows keep
//   MobileE164 and leave Email NULL (never both channels on one row).
// - IX_OtpChallenge_Email_Purpose mirrors the mobile lookup index so the
//   verify path stays a single indexed seek (latest first by CreatedAtUtc).
// No data moves; existing rows are untouched (Email defaults NULL).

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M128_EmailOtpChallenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "identity",
                table: "OtpChallenges",
                type: "nvarchar(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OtpChallenge_Email_Purpose",
                schema: "identity",
                table: "OtpChallenges",
                columns: new[] { "Email", "Purpose", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OtpChallenge_Email_Purpose",
                schema: "identity",
                table: "OtpChallenges");

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "identity",
                table: "OtpChallenges");
        }
    }
}
