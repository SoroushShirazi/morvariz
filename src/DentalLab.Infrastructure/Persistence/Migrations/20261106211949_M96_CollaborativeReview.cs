using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M96_CollaborativeReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reviews");

            migrationBuilder.CreateTable(
                name: "ReviewActivity",
                schema: "reviews",
                columns: table => new
                {
                    ActivityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewActivity", x => x.ActivityId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewAssignments",
                schema: "reviews",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedToMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAssignments", x => x.AssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewComments",
                schema: "reviews",
                columns: table => new
                {
                    CommentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ParentCommentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EditedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewComments", x => x.CommentId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewItems",
                schema: "reviews",
                columns: table => new
                {
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Tooth = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    AnchorJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MeasurementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MeshAnalysisId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MeshFindingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ComparisonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewItems", x => x.ItemId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewParticipants",
                schema: "reviews",
                columns: table => new
                {
                    ParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InvitedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvitedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    JoinedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RemovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewParticipants", x => x.ParticipantId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewPresence",
                schema: "reviews",
                columns: table => new
                {
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSeenAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewPresence", x => x.ConnectionId);
                });

            migrationBuilder.CreateTable(
                name: "ReviewSessions",
                schema: "reviews",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DesignId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DesignRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DesignRevisionNumber = table.Column<int>(type: "int", nullable: true),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetVersion = table.Column<int>(type: "int", nullable: false),
                    AssetSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AssetFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReopenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewSessions", x => x.SessionId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewActivity_Org_Session_Time",
                schema: "reviews",
                table: "ReviewActivity",
                columns: new[] { "OrgId", "SessionId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAssignment_Org_Item_Active",
                schema: "reviews",
                table: "ReviewAssignments",
                columns: new[] { "OrgId", "SessionId", "ItemId", "EndedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewComment_Org_Item_Time",
                schema: "reviews",
                table: "ReviewComments",
                columns: new[] { "OrgId", "SessionId", "ItemId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewItem_Org_Session_Status",
                schema: "reviews",
                table: "ReviewItems",
                columns: new[] { "OrgId", "SessionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewItem_Org_Session_Time",
                schema: "reviews",
                table: "ReviewItems",
                columns: new[] { "OrgId", "SessionId", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewParticipant_Org_Member_Status",
                schema: "reviews",
                table: "ReviewParticipants",
                columns: new[] { "OrgId", "MembershipId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ReviewParticipant_Session_Member",
                schema: "reviews",
                table: "ReviewParticipants",
                columns: new[] { "OrgId", "SessionId", "MembershipId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewPresence_Org_Session_Seen",
                schema: "reviews",
                table: "ReviewPresence",
                columns: new[] { "OrgId", "SessionId", "LastSeenAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSession_Org_Asset_Version",
                schema: "reviews",
                table: "ReviewSessions",
                columns: new[] { "OrgId", "AssetId", "AssetVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSession_Org_Case_Time",
                schema: "reviews",
                table: "ReviewSessions",
                columns: new[] { "OrgId", "CaseId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReviewActivity",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewAssignments",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewComments",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewItems",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewParticipants",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewPresence",
                schema: "reviews");

            migrationBuilder.DropTable(
                name: "ReviewSessions",
                schema: "reviews");
        }
    }
}
