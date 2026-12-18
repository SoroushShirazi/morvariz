// Module 06: persistence mappings for Workforce & Skills Management.
// Tables live in the `workforce` schema. The canonical Skill row stays in the
// existing identity.Skills table; MemberSkill is extended in place.

using DentalLab.Domain.Workforce;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SkillCategoryConfiguration : IEntityTypeConfiguration<SkillCategory>
{
    public void Configure(EntityTypeBuilder<SkillCategory> b)
    {
        b.ToTable("SkillCategories", "workforce");
        b.HasKey(x => x.CategoryId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_WorkforceSkillCategory_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_WorkforceSkillCategory_Org_Active");
    }
}

public sealed class SkillDefinitionProfileConfiguration : IEntityTypeConfiguration<SkillDefinitionProfile>
{
    public void Configure(EntityTypeBuilder<SkillDefinitionProfile> b)
    {
        b.ToTable("SkillDefinitionProfiles", "workforce");
        b.HasKey(x => x.SkillId);
        b.Property(x => x.Code).HasMaxLength(64);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.DefaultAssessmentMethod).HasMaxLength(64);
        b.Property(x => x.Source).HasMaxLength(32).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasFilter("[Code] IS NOT NULL")
            .HasDatabaseName("UX_WorkforceSkillProfile_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.CategoryId }).HasDatabaseName("IX_WorkforceSkillProfile_Org_Category");
        b.HasIndex(x => new { x.OrgId, x.ParentSkillId }).HasDatabaseName("IX_WorkforceSkillProfile_Org_Parent");
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_WorkforceSkillProfile_Org_Active");
    }
}

public sealed class SkillDefinitionVersionConfiguration : IEntityTypeConfiguration<SkillDefinitionVersion>
{
    public void Configure(EntityTypeBuilder<SkillDefinitionVersion> b)
    {
        b.ToTable("SkillDefinitionVersions", "workforce");
        b.HasKey(x => x.VersionId);
        b.Property(x => x.SnapshotJson).IsRequired();
        b.Property(x => x.ChangeNote).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.SkillId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_WorkforceSkillVersion_Org_Skill_Version");
    }
}

public sealed class SkillRelationConfiguration : IEntityTypeConfiguration<SkillRelation>
{
    public void Configure(EntityTypeBuilder<SkillRelation> b)
    {
        b.ToTable("SkillRelations", "workforce");
        b.HasKey(x => x.RelationId);
        b.Property(x => x.RelationKind).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.SkillId, x.RelatedSkillId, x.RelationKind }).IsUnique()
            .HasDatabaseName("UX_WorkforceSkillRelation_Unique");
        b.HasIndex(x => new { x.OrgId, x.RelatedSkillId }).HasDatabaseName("IX_WorkforceSkillRelation_Target");
    }
}

public sealed class SkillApplicabilityConfiguration : IEntityTypeConfiguration<SkillApplicability>
{
    public void Configure(EntityTypeBuilder<SkillApplicability> b)
    {
        b.ToTable("SkillApplicabilities", "workforce");
        b.HasKey(x => x.ApplicabilityId);
        b.Property(x => x.ScopeKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.ScopeValue).HasMaxLength(150);
        b.HasIndex(x => new { x.OrgId, x.SkillId, x.ScopeKind }).HasDatabaseName("IX_WorkforceSkillApplicability_Org_Skill");
    }
}

public sealed class ProficiencyFrameworkConfiguration : IEntityTypeConfiguration<ProficiencyFramework>
{
    public void Configure(EntityTypeBuilder<ProficiencyFramework> b)
    {
        b.ToTable("ProficiencyFrameworks", "workforce");
        b.HasKey(x => x.FrameworkId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_WorkforceProficiencyFramework_Org_Code");
    }
}

public sealed class ProficiencyLevelConfiguration : IEntityTypeConfiguration<ProficiencyLevel>
{
    public void Configure(EntityTypeBuilder<ProficiencyLevel> b)
    {
        b.ToTable("ProficiencyLevels", "workforce");
        b.HasKey(x => x.LevelId);
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.AssessmentCriteria).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.FrameworkId, x.Ordinal }).IsUnique()
            .HasDatabaseName("UX_WorkforceProficiencyLevel_Org_Framework_Ordinal");
        b.HasIndex(x => new { x.OrgId, x.FrameworkId, x.Code }).IsUnique()
            .HasDatabaseName("UX_WorkforceProficiencyLevel_Org_Framework_Code");
    }
}

public sealed class TechnicianProfileConfiguration : IEntityTypeConfiguration<TechnicianProfile>
{
    public void Configure(EntityTypeBuilder<TechnicianProfile> b)
    {
        b.ToTable("TechnicianProfiles", "workforce");
        b.HasKey(x => x.MembershipId);
        b.Property(x => x.ProfessionalIdentifier).HasMaxLength(50);
        b.Property(x => x.JobTitle).HasMaxLength(120);
        b.Property(x => x.ProfessionalRole).HasMaxLength(80);
        b.Property(x => x.Biography).HasMaxLength(2000);
        b.Property(x => x.ContactEmail).HasMaxLength(200);
        b.Property(x => x.ContactPhone).HasMaxLength(50);
        b.Property(x => x.OperationalStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ProfessionalIdentifier }).IsUnique()
            .HasFilter("[ProfessionalIdentifier] IS NOT NULL")
            .HasDatabaseName("UX_TechnicianProfile_Org_Identifier");
        b.HasIndex(x => new { x.OrgId, x.OperationalStatus }).HasDatabaseName("IX_TechnicianProfile_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.PrimaryDepartmentId }).HasDatabaseName("IX_TechnicianProfile_Org_Dept");
        b.HasIndex(x => new { x.OrgId, x.PrimaryWorkcellId }).HasDatabaseName("IX_TechnicianProfile_Org_Workcell");
    }
}

public sealed class TechnicianStatusHistoryConfiguration : IEntityTypeConfiguration<TechnicianStatusHistory>
{
    public void Configure(EntityTypeBuilder<TechnicianStatusHistory> b)
    {
        b.ToTable("TechnicianStatusHistories", "workforce");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.PreviousStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.NewStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.OccurredAtUtc }).HasDatabaseName("IX_TechnicianStatusHistory_Org_Member");
    }
}

public sealed class TechnicianWorkcenterAssignmentConfiguration : IEntityTypeConfiguration<TechnicianWorkcenterAssignment>
{
    public void Configure(EntityTypeBuilder<TechnicianWorkcenterAssignment> b)
    {
        b.ToTable("TechnicianWorkcenterAssignments", "workforce");
        b.HasKey(x => x.AssignmentId);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_WorkforceWorkcenterAssign_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.WorkcellId }).HasDatabaseName("IX_WorkforceWorkcenterAssign_Org_Workcell");
    }
}

public sealed class CompetencyAssessmentConfiguration : IEntityTypeConfiguration<CompetencyAssessment>
{
    public void Configure(EntityTypeBuilder<CompetencyAssessment> b)
    {
        b.ToTable("CompetencyAssessments", "workforce");
        b.HasKey(x => x.AssessmentId);
        b.Property(x => x.Method).HasMaxLength(64).IsRequired();
        b.Property(x => x.Result).HasMaxLength(24).IsRequired();
        b.Property(x => x.PreviousStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.CriteriaNotes).HasMaxLength(2000);
        b.Property(x => x.EvidenceNote).HasMaxLength(2000);
        b.Property(x => x.ReviewerComments).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.SkillId }).HasDatabaseName("IX_CompetencyAssessment_Org_Member_Skill");
        b.HasIndex(x => new { x.OrgId, x.AssessorMembershipId }).HasDatabaseName("IX_CompetencyAssessment_Org_Assessor");
        b.HasIndex(x => new { x.OrgId, x.Result }).HasDatabaseName("IX_CompetencyAssessment_Org_Result");
    }
}

public sealed class CompetencyStateHistoryConfiguration : IEntityTypeConfiguration<CompetencyStateHistory>
{
    public void Configure(EntityTypeBuilder<CompetencyStateHistory> b)
    {
        b.ToTable("CompetencyStateHistories", "workforce");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.PreviousStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.NewStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.EvidenceReference).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.SkillId, x.OccurredAtUtc })
            .HasDatabaseName("IX_CompetencyStateHistory_Org_Member_Skill");
    }
}

public sealed class CertificationTypeConfiguration : IEntityTypeConfiguration<CertificationType>
{
    public void Configure(EntityTypeBuilder<CertificationType> b)
    {
        b.ToTable("CertificationTypes", "workforce");
        b.HasKey(x => x.CertificationTypeId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.IssuingOrganization).HasMaxLength(200);
        b.Property(x => x.RequiredIssuingBody).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Category).HasMaxLength(80);
        b.Property(x => x.RenewalRequirements).HasMaxLength(1000);
        b.Property(x => x.ApplicableOperationsJson).IsRequired();
        b.Property(x => x.ApplicableSkillIdsJson).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_CertificationType_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_CertificationType_Org_Active");
    }
}

public sealed class TechnicianCertificationConfiguration : IEntityTypeConfiguration<TechnicianCertification>
{
    public void Configure(EntityTypeBuilder<TechnicianCertification> b)
    {
        b.ToTable("TechnicianCertifications", "workforce");
        b.HasKey(x => x.CertificationId);
        b.Property(x => x.CertificateNumber).HasMaxLength(100);
        b.Property(x => x.IssuingOrganization).HasMaxLength(200);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.VerificationMethod).HasMaxLength(80);
        b.Property(x => x.Restrictions).HasMaxLength(500);
        b.Property(x => x.RenewalStatus).HasMaxLength(32);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_TechnicianCert_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.CertificationTypeId }).HasDatabaseName("IX_TechnicianCert_Org_Type");
        b.HasIndex(x => new { x.OrgId, x.Status, x.ExpiryDate }).HasDatabaseName("IX_TechnicianCert_Org_Status_Expiry");
    }
}

public sealed class CertificationStateHistoryConfiguration : IEntityTypeConfiguration<CertificationStateHistory>
{
    public void Configure(EntityTypeBuilder<CertificationStateHistory> b)
    {
        b.ToTable("CertificationStateHistories", "workforce");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.PreviousStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.NewStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.CertificationId, x.OccurredAtUtc }).HasDatabaseName("IX_CertStateHistory_Org_Cert");
    }
}

public sealed class QualificationRequirementConfiguration : IEntityTypeConfiguration<QualificationRequirement>
{
    public void Configure(EntityTypeBuilder<QualificationRequirement> b)
    {
        b.ToTable("QualificationRequirements", "workforce");
        b.HasKey(x => x.RequirementId);
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.OperationKey).HasMaxLength(100);
        b.Property(x => x.OperationName).HasMaxLength(150);
        b.Property(x => x.ProductCategory).HasMaxLength(100);
        b.Property(x => x.Mode).HasMaxLength(8).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_QualReq_Org_Active");
        b.HasIndex(x => new { x.OrgId, x.OperationKey }).HasDatabaseName("IX_QualReq_Org_OperationKey");
        b.HasIndex(x => new { x.OrgId, x.OperationName }).HasDatabaseName("IX_QualReq_Org_OperationName");
    }
}

public sealed class QualificationRequirementSkillConfiguration : IEntityTypeConfiguration<QualificationRequirementSkill>
{
    public void Configure(EntityTypeBuilder<QualificationRequirementSkill> b)
    {
        b.ToTable("QualificationRequirementSkills", "workforce");
        b.HasKey(x => new { x.RequirementId, x.SkillId });
        b.HasIndex(x => new { x.OrgId, x.SkillId }).HasDatabaseName("IX_QualReqSkill_Org_Skill");
    }
}

public sealed class TechnicianAvailabilityConfiguration : IEntityTypeConfiguration<TechnicianAvailability>
{
    public void Configure(EntityTypeBuilder<TechnicianAvailability> b)
    {
        b.ToTable("TechnicianAvailability", "workforce");
        b.HasKey(x => x.AvailabilityId);
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Visibility).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.StartUtc }).HasDatabaseName("IX_WorkforceAvailability_Org_Member_Start");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_WorkforceAvailability_Org_Status");
    }
}

public sealed class SkillDevelopmentPlanConfiguration : IEntityTypeConfiguration<SkillDevelopmentPlan>
{
    public void Configure(EntityTypeBuilder<SkillDevelopmentPlan> b)
    {
        b.ToTable("SkillDevelopmentPlans", "workforce");
        b.HasKey(x => x.PlanId);
        b.Property(x => x.Objective).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ReviewNotes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_DevPlan_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_DevPlan_Org_Status");
    }
}

public sealed class DevelopmentMilestoneConfiguration : IEntityTypeConfiguration<DevelopmentMilestone>
{
    public void Configure(EntityTypeBuilder<DevelopmentMilestone> b)
    {
        b.ToTable("DevelopmentMilestones", "workforce");
        b.HasKey(x => x.MilestoneId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.EvidenceNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.PlanId }).HasDatabaseName("IX_DevMilestone_Org_Plan");
    }
}

public sealed class WorkforceDocumentConfiguration : IEntityTypeConfiguration<WorkforceDocument>
{
    public void Configure(EntityTypeBuilder<WorkforceDocument> b)
    {
        b.ToTable("WorkforceDocuments", "workforce");
        b.HasKey(x => x.DocumentId);
        b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(300).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.CreatedAtUtc }).HasDatabaseName("IX_WorkforceDocument_Org_Member");
        b.HasIndex(x => new { x.OrgId, x.Sha256 }).HasDatabaseName("IX_WorkforceDocument_Org_Sha");
    }
}

public sealed class WorkforceScheduleRevalidationConfiguration : IEntityTypeConfiguration<WorkforceScheduleRevalidation>
{
    public void Configure(EntityTypeBuilder<WorkforceScheduleRevalidation> b)
    {
        b.ToTable("WorkforceScheduleRevalidations", "workforce");
        b.HasKey(x => x.RevalidationId);
        b.Property(x => x.TriggerEvent).HasMaxLength(64).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_WorkforceRevalidation_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.Status }).HasDatabaseName("IX_WorkforceRevalidation_Org_Member");
    }
}

public sealed class WorkforceSettingsConfiguration : IEntityTypeConfiguration<WorkforceSettings>
{
    public void Configure(EntityTypeBuilder<WorkforceSettings> b)
    {
        b.ToTable("WorkforceSettings", "workforce");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.ExpiryWarningDaysCsv).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class TechnicianAssignmentHistoryConfiguration : IEntityTypeConfiguration<TechnicianAssignmentHistory>
{
    public void Configure(EntityTypeBuilder<TechnicianAssignmentHistory> b)
    {
        b.ToTable("TechnicianAssignmentHistories", "workforce");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.OperationKey).HasMaxLength(100);
        b.Property(x => x.OperationName).HasMaxLength(150);
        b.Property(x => x.Source).HasMaxLength(32).IsRequired();
        b.Property(x => x.Action).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.QualificationSnapshotJson).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.TaskId, x.OccurredAtUtc }).HasDatabaseName("IX_TechAssignmentHistory_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.TechnicianMembershipId, x.OccurredAtUtc }).HasDatabaseName("IX_TechAssignmentHistory_Org_Member");
    }
}
