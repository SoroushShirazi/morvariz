using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M143_WorkforceSkillsManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "workforce");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AssessedAtUtc",
                schema: "identity",
                table: "MemberSkills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssessorMembershipId",
                schema: "identity",
                table: "MemberSkills",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClaimedLevelOrdinal",
                schema: "identity",
                table: "MemberSkills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EffectiveFromUtc",
                schema: "identity",
                table: "MemberSkills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EvidenceDocumentId",
                schema: "identity",
                table: "MemberSkills",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EvidenceNote",
                schema: "identity",
                table: "MemberSkills",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiresAtUtc",
                schema: "identity",
                table: "MemberSkills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAssessmentDueAtUtc",
                schema: "identity",
                table: "MemberSkills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Restrictions",
                schema: "identity",
                table: "MemberSkills",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "MemberSkills",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "identity",
                table: "MemberSkills",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "LegacyUnverified");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAtUtc",
                schema: "identity",
                table: "MemberSkills",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationSource",
                schema: "identity",
                table: "MemberSkills",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VerifiedLevelOrdinal",
                schema: "identity",
                table: "MemberSkills",
                type: "int",
                nullable: true);

            // Module 06 legacy conversion: rows with append-only Verified evidence
            // become evidence-backed Verified (provenance explicit, level 1 default);
            // everything else stays LegacyUnverified and is excluded by Module 05.
            migrationBuilder.Sql("""
                UPDATE ms
                SET ms.Status = CASE WHEN EXISTS (
                        SELECT 1 FROM [identity].[SkillEvidence] e
                        WHERE e.[OrgId] = ms.[OrgId] AND e.[MembershipId] = ms.[MembershipId]
                          AND e.[SkillId] = ms.[SkillId] AND e.[Kind] = N'Verified')
                    THEN N'Verified' ELSE N'LegacyUnverified' END,
                    ms.VerificationSource = CASE WHEN EXISTS (
                        SELECT 1 FROM [identity].[SkillEvidence] e
                        WHERE e.[OrgId] = ms.[OrgId] AND e.[MembershipId] = ms.[MembershipId]
                          AND e.[SkillId] = ms.[SkillId] AND e.[Kind] = N'Verified')
                    THEN N'LegacyEvidence' ELSE N'LegacyGrant' END,
                    ms.VerifiedLevelOrdinal = CASE WHEN EXISTS (
                        SELECT 1 FROM [identity].[SkillEvidence] e
                        WHERE e.[OrgId] = ms.[OrgId] AND e.[MembershipId] = ms.[MembershipId]
                          AND e.[SkillId] = ms.[SkillId] AND e.[Kind] = N'Verified')
                    THEN 1 ELSE NULL END,
                    ms.EffectiveFromUtc = CASE WHEN EXISTS (
                        SELECT 1 FROM [identity].[SkillEvidence] e
                        WHERE e.[OrgId] = ms.[OrgId] AND e.[MembershipId] = ms.[MembershipId]
                          AND e.[SkillId] = ms.[SkillId] AND e.[Kind] = N'Verified')
                    THEN ms.[GrantedAtUtc] ELSE NULL END,
                    ms.UpdatedAtUtc = SYSUTCDATETIME()
                FROM [identity].[MemberSkills] ms;
                """);

            migrationBuilder.CreateTable(
                name: "CertificationStateHistories",
                schema: "workforce",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CertificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificationStateHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "CertificationTypes",
                schema: "workforce",
                columns: table => new
                {
                    CertificationTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IssuingOrganization = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RequiredIssuingBody = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    DefaultValidityMonths = table.Column<int>(type: "int", nullable: true),
                    RenewalRequirements = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    ApplicableOperationsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ApplicableSkillIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificationTypes", x => x.CertificationTypeId);
                });

            migrationBuilder.CreateTable(
                name: "CompetencyAssessments",
                schema: "workforce",
                columns: table => new
                {
                    AssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Result = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AssessorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledForUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PreviousStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PreviousLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    ClaimedLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    AssessedLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    CriteriaNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    EvidenceNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewerComments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    NextAssessmentDueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompetencyAssessments", x => x.AssessmentId);
                });

            migrationBuilder.CreateTable(
                name: "CompetencyStateHistories",
                schema: "workforce",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PreviousLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    NewLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EvidenceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompetencyStateHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "DevelopmentMilestones",
                schema: "workforce",
                columns: table => new
                {
                    MilestoneId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    EvidenceNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DevelopmentMilestones", x => x.MilestoneId);
                });

            migrationBuilder.CreateTable(
                name: "ProficiencyFrameworks",
                schema: "workforce",
                columns: table => new
                {
                    FrameworkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProficiencyFrameworks", x => x.FrameworkId);
                });

            migrationBuilder.CreateTable(
                name: "ProficiencyLevels",
                schema: "workforce",
                columns: table => new
                {
                    LevelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FrameworkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    AssessmentCriteria = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProficiencyLevels", x => x.LevelId);
                });

            migrationBuilder.CreateTable(
                name: "QualificationRequirements",
                schema: "workforce",
                columns: table => new
                {
                    RequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    OperationKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OperationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EquipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Mode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    MinLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    RequireVerified = table.Column<bool>(type: "bit", nullable: false),
                    RequireCurrentCertification = table.Column<bool>(type: "bit", nullable: false),
                    RequiredCertificationTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequireEquipmentAuthorization = table.Column<bool>(type: "bit", nullable: false),
                    RequireWorkcenterAssignment = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualificationRequirements", x => x.RequirementId);
                });

            migrationBuilder.CreateTable(
                name: "QualificationRequirementSkills",
                schema: "workforce",
                columns: table => new
                {
                    RequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinLevelOrdinal = table.Column<int>(type: "int", nullable: false),
                    RequireVerified = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualificationRequirementSkills", x => new { x.RequirementId, x.SkillId });
                });

            migrationBuilder.CreateTable(
                name: "SkillApplicabilities",
                schema: "workforce",
                columns: table => new
                {
                    ApplicabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScopeKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScopeValue = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillApplicabilities", x => x.ApplicabilityId);
                });

            migrationBuilder.CreateTable(
                name: "SkillCategories",
                schema: "workforce",
                columns: table => new
                {
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillCategories", x => x.CategoryId);
                });

            migrationBuilder.CreateTable(
                name: "SkillDefinitionProfiles",
                schema: "workforce",
                columns: table => new
                {
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ParentSkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultAssessmentMethod = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DefaultValidityDays = table.Column<int>(type: "int", nullable: true),
                    RequiredCertificationTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillDefinitionProfiles", x => x.SkillId);
                });

            migrationBuilder.CreateTable(
                name: "SkillDefinitionVersions",
                schema: "workforce",
                columns: table => new
                {
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangeNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillDefinitionVersions", x => x.VersionId);
                });

            migrationBuilder.CreateTable(
                name: "SkillDevelopmentPlans",
                schema: "workforce",
                columns: table => new
                {
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetSkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    TargetLevelOrdinal = table.Column<int>(type: "int", nullable: false),
                    Objective = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    MentorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupervisorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetCompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AssessmentRequired = table.Column<bool>(type: "bit", nullable: false),
                    ReviewNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillDevelopmentPlans", x => x.PlanId);
                });

            migrationBuilder.CreateTable(
                name: "SkillRelations",
                schema: "workforce",
                columns: table => new
                {
                    RelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelatedSkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    MinLevelOrdinal = table.Column<int>(type: "int", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillRelations", x => x.RelationId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianAssignmentHistories",
                schema: "workforce",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OperationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    TechnicianMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousTechnicianMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PlannedMinutes = table.Column<int>(type: "int", nullable: true),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    QualificationSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianAssignmentHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianAvailability",
                schema: "workforce",
                columns: table => new
                {
                    AvailabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Visibility = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianAvailability", x => x.AvailabilityId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianCertifications",
                schema: "workforce",
                columns: table => new
                {
                    CertificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CertificationTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CertificateNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IssuingOrganization = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VerificationMethod = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ReviewerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupportingDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Restrictions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RenewalStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    VerifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RenewalOfCertificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersededByCertificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianCertifications", x => x.CertificationId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianProfiles",
                schema: "workforce",
                columns: table => new
                {
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfessionalIdentifier = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    JobTitle = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ProfessionalRole = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    PrimaryDepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrimaryWorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Biography = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ContactEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ContactPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    JoinedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OperationalStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianProfiles", x => x.MembershipId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianStatusHistories",
                schema: "workforce",
                columns: table => new
                {
                    HistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    NewStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianStatusHistories", x => x.HistoryId);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianWorkcenterAssignments",
                schema: "workforce",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkcellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianWorkcenterAssignments", x => x.AssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "WorkforceDocuments",
                schema: "workforce",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    LinkedEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploadedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkforceDocuments", x => x.DocumentId);
                });

            migrationBuilder.CreateTable(
                name: "WorkforceScheduleRevalidations",
                schema: "workforce",
                columns: table => new
                {
                    RevalidationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TriggerEvent = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkforceScheduleRevalidations", x => x.RevalidationId);
                });

            migrationBuilder.CreateTable(
                name: "WorkforceSettings",
                schema: "workforce",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SeparationOfDutiesEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AllowSelfApprovalException = table.Column<bool>(type: "bit", nullable: false),
                    ExpiryWarningDaysCsv = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UnderutilizedPercent = table.Column<int>(type: "int", nullable: false),
                    HighWorkloadPercent = table.Column<int>(type: "int", nullable: false),
                    OverloadedPercent = table.Column<int>(type: "int", nullable: false),
                    EnforceStrictVerificationOnAssignment = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkforceSettings", x => x.OrgId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberSkill_Org_Status",
                schema: "identity",
                table: "MemberSkills",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CertStateHistory_Org_Cert",
                schema: "workforce",
                table: "CertificationStateHistories",
                columns: new[] { "OrgId", "CertificationId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CertificationType_Org_Active",
                schema: "workforce",
                table: "CertificationTypes",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_CertificationType_Org_Code",
                schema: "workforce",
                table: "CertificationTypes",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompetencyAssessment_Org_Assessor",
                schema: "workforce",
                table: "CompetencyAssessments",
                columns: new[] { "OrgId", "AssessorMembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_CompetencyAssessment_Org_Member_Skill",
                schema: "workforce",
                table: "CompetencyAssessments",
                columns: new[] { "OrgId", "MembershipId", "SkillId" });

            migrationBuilder.CreateIndex(
                name: "IX_CompetencyAssessment_Org_Result",
                schema: "workforce",
                table: "CompetencyAssessments",
                columns: new[] { "OrgId", "Result" });

            migrationBuilder.CreateIndex(
                name: "IX_CompetencyStateHistory_Org_Member_Skill",
                schema: "workforce",
                table: "CompetencyStateHistories",
                columns: new[] { "OrgId", "MembershipId", "SkillId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DevMilestone_Org_Plan",
                schema: "workforce",
                table: "DevelopmentMilestones",
                columns: new[] { "OrgId", "PlanId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceProficiencyFramework_Org_Code",
                schema: "workforce",
                table: "ProficiencyFrameworks",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceProficiencyLevel_Org_Framework_Code",
                schema: "workforce",
                table: "ProficiencyLevels",
                columns: new[] { "OrgId", "FrameworkId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceProficiencyLevel_Org_Framework_Ordinal",
                schema: "workforce",
                table: "ProficiencyLevels",
                columns: new[] { "OrgId", "FrameworkId", "Ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QualReq_Org_Active",
                schema: "workforce",
                table: "QualificationRequirements",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_QualReq_Org_OperationKey",
                schema: "workforce",
                table: "QualificationRequirements",
                columns: new[] { "OrgId", "OperationKey" });

            migrationBuilder.CreateIndex(
                name: "IX_QualReq_Org_OperationName",
                schema: "workforce",
                table: "QualificationRequirements",
                columns: new[] { "OrgId", "OperationName" });

            migrationBuilder.CreateIndex(
                name: "IX_QualReqSkill_Org_Skill",
                schema: "workforce",
                table: "QualificationRequirementSkills",
                columns: new[] { "OrgId", "SkillId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillApplicability_Org_Skill",
                schema: "workforce",
                table: "SkillApplicabilities",
                columns: new[] { "OrgId", "SkillId", "ScopeKind" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillCategory_Org_Active",
                schema: "workforce",
                table: "SkillCategories",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceSkillCategory_Org_Code",
                schema: "workforce",
                table: "SkillCategories",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillProfile_Org_Active",
                schema: "workforce",
                table: "SkillDefinitionProfiles",
                columns: new[] { "OrgId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillProfile_Org_Category",
                schema: "workforce",
                table: "SkillDefinitionProfiles",
                columns: new[] { "OrgId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillProfile_Org_Parent",
                schema: "workforce",
                table: "SkillDefinitionProfiles",
                columns: new[] { "OrgId", "ParentSkillId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceSkillProfile_Org_Code",
                schema: "workforce",
                table: "SkillDefinitionProfiles",
                columns: new[] { "OrgId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceSkillVersion_Org_Skill_Version",
                schema: "workforce",
                table: "SkillDefinitionVersions",
                columns: new[] { "OrgId", "SkillId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DevPlan_Org_Member",
                schema: "workforce",
                table: "SkillDevelopmentPlans",
                columns: new[] { "OrgId", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_DevPlan_Org_Status",
                schema: "workforce",
                table: "SkillDevelopmentPlans",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceSkillRelation_Target",
                schema: "workforce",
                table: "SkillRelations",
                columns: new[] { "OrgId", "RelatedSkillId" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkforceSkillRelation_Unique",
                schema: "workforce",
                table: "SkillRelations",
                columns: new[] { "OrgId", "SkillId", "RelatedSkillId", "RelationKind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechAssignmentHistory_Org_Member",
                schema: "workforce",
                table: "TechnicianAssignmentHistories",
                columns: new[] { "OrgId", "TechnicianMembershipId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TechAssignmentHistory_Org_Task",
                schema: "workforce",
                table: "TechnicianAssignmentHistories",
                columns: new[] { "OrgId", "TaskId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceAvailability_Org_Member_Start",
                schema: "workforce",
                table: "TechnicianAvailability",
                columns: new[] { "OrgId", "MembershipId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceAvailability_Org_Status",
                schema: "workforce",
                table: "TechnicianAvailability",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianCert_Org_Member",
                schema: "workforce",
                table: "TechnicianCertifications",
                columns: new[] { "OrgId", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianCert_Org_Status_Expiry",
                schema: "workforce",
                table: "TechnicianCertifications",
                columns: new[] { "OrgId", "Status", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianCert_Org_Type",
                schema: "workforce",
                table: "TechnicianCertifications",
                columns: new[] { "OrgId", "CertificationTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianProfile_Org_Dept",
                schema: "workforce",
                table: "TechnicianProfiles",
                columns: new[] { "OrgId", "PrimaryDepartmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianProfile_Org_Status",
                schema: "workforce",
                table: "TechnicianProfiles",
                columns: new[] { "OrgId", "OperationalStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianProfile_Org_Workcell",
                schema: "workforce",
                table: "TechnicianProfiles",
                columns: new[] { "OrgId", "PrimaryWorkcellId" });

            migrationBuilder.CreateIndex(
                name: "UX_TechnicianProfile_Org_Identifier",
                schema: "workforce",
                table: "TechnicianProfiles",
                columns: new[] { "OrgId", "ProfessionalIdentifier" },
                unique: true,
                filter: "[ProfessionalIdentifier] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianStatusHistory_Org_Member",
                schema: "workforce",
                table: "TechnicianStatusHistories",
                columns: new[] { "OrgId", "MembershipId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceWorkcenterAssign_Org_Member",
                schema: "workforce",
                table: "TechnicianWorkcenterAssignments",
                columns: new[] { "OrgId", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceWorkcenterAssign_Org_Workcell",
                schema: "workforce",
                table: "TechnicianWorkcenterAssignments",
                columns: new[] { "OrgId", "WorkcellId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceDocument_Org_Member",
                schema: "workforce",
                table: "WorkforceDocuments",
                columns: new[] { "OrgId", "MembershipId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceDocument_Org_Sha",
                schema: "workforce",
                table: "WorkforceDocuments",
                columns: new[] { "OrgId", "Sha256" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceRevalidation_Org_Member",
                schema: "workforce",
                table: "WorkforceScheduleRevalidations",
                columns: new[] { "OrgId", "MembershipId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkforceRevalidation_Org_Status",
                schema: "workforce",
                table: "WorkforceScheduleRevalidations",
                columns: new[] { "OrgId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CertificationStateHistories",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "CertificationTypes",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "CompetencyAssessments",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "CompetencyStateHistories",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "DevelopmentMilestones",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "ProficiencyFrameworks",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "ProficiencyLevels",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "QualificationRequirements",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "QualificationRequirementSkills",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillApplicabilities",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillCategories",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillDefinitionProfiles",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillDefinitionVersions",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillDevelopmentPlans",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "SkillRelations",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianAssignmentHistories",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianAvailability",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianCertifications",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianProfiles",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianStatusHistories",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "TechnicianWorkcenterAssignments",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "WorkforceDocuments",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "WorkforceScheduleRevalidations",
                schema: "workforce");

            migrationBuilder.DropTable(
                name: "WorkforceSettings",
                schema: "workforce");

            migrationBuilder.DropIndex(
                name: "IX_MemberSkill_Org_Status",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "AssessedAtUtc",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "AssessorMembershipId",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "ClaimedLevelOrdinal",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "EffectiveFromUtc",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "EvidenceDocumentId",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "EvidenceNote",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "ExpiresAtUtc",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "NextAssessmentDueAtUtc",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "Restrictions",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "VerificationSource",
                schema: "identity",
                table: "MemberSkills");

            migrationBuilder.DropColumn(
                name: "VerifiedLevelOrdinal",
                schema: "identity",
                table: "MemberSkills");
        }
    }
}
